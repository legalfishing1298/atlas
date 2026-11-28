// Atlas's front end for melonDS on iOS: melonDS's Platform layer and a small C interface (amds_*) for P/Invoke.
// One console at a time, driven from one thread. Saves are not written by melonDS here: Atlas reads the save memory
// itself (amds_save) and decides what to do with it, as it does for mGBA.
#include <chrono>
#include <condition_variable>
#include <cstdarg>
#include <cstdio>
#include <cstring>
#include <ctime>
#include <memory>
#include <mutex>
#include <string>
#include <thread>

#include "NDS.h"
#include "NDSCart.h"
#include "Platform.h"
#include "SPI_Firmware.h"

using namespace melonDS;

namespace
{
std::unique_ptr<NDS> console;
std::string scratch = "/tmp";
}

namespace melonDS::Platform
{
void SignalStop(StopReason, void*) {}

std::string GetLocalFilePath(const std::string& filename)
{
    if (!filename.empty() && filename[0] == '/') return filename;
    return scratch + "/" + filename;
}

struct FileHandle { FILE* file; };

static const char* ModeString(FileMode mode)
{
    bool text = mode & FileMode::Text;
    if ((mode & FileMode::ReadWrite) == FileMode::ReadWrite)
        return (mode & FileMode::Preserve) ? (text ? "r+" : "r+b") : (text ? "w+" : "w+b");
    if (mode & FileMode::Append) return text ? "a" : "ab";
    if (mode & FileMode::Write) return text ? "w" : "wb";
    return text ? "r" : "rb";
}

FileHandle* OpenFile(const std::string& path, FileMode mode)
{
    if ((mode & FileMode::NoCreate) && !FileExists(path)) return nullptr;
    FILE* file = fopen(path.c_str(), ModeString(mode));
    return file ? new FileHandle{file} : nullptr;
}
FileHandle* OpenLocalFile(const std::string& path, FileMode mode) { return OpenFile(GetLocalFilePath(path), mode); }
bool FileExists(const std::string& name) { FILE* f = fopen(name.c_str(), "rb"); if (!f) return false; fclose(f); return true; }
bool LocalFileExists(const std::string& name) { return FileExists(GetLocalFilePath(name)); }
bool CheckFileWritable(const std::string& filepath) { FILE* f = fopen(filepath.c_str(), "ab"); if (!f) return false; fclose(f); return true; }
bool CheckLocalFileWritable(const std::string& filepath) { return CheckFileWritable(GetLocalFilePath(filepath)); }
bool CloseFile(FileHandle* file) { bool ok = fclose(file->file) == 0; delete file; return ok; }
bool IsEndOfFile(FileHandle* file) { return feof(file->file) != 0; }
bool FileReadLine(char* str, int count, FileHandle* file) { return fgets(str, count, file->file) != nullptr; }
u64 FilePosition(FileHandle* file) { return (u64)ftell(file->file); }
bool FileSeek(FileHandle* file, s64 offset, FileSeekOrigin origin)
{
    int whence = origin == FileSeekOrigin::Start ? SEEK_SET : origin == FileSeekOrigin::Current ? SEEK_CUR : SEEK_END;
    return fseek(file->file, (long)offset, whence) == 0;
}
void FileRewind(FileHandle* file) { rewind(file->file); }
u64 FileRead(void* data, u64 size, u64 count, FileHandle* file) { return fread(data, size, count, file->file); }
bool FileFlush(FileHandle* file) { return fflush(file->file) == 0; }
u64 FileWrite(const void* data, u64 size, u64 count, FileHandle* file) { return fwrite(data, size, count, file->file); }
u64 FileWriteFormatted(FileHandle* file, const char* fmt, ...)
{
    va_list args; va_start(args, fmt); int n = vfprintf(file->file, fmt, args); va_end(args);
    return n < 0 ? 0 : (u64)n;
}
u64 FileLength(FileHandle* file)
{
    long at = ftell(file->file); fseek(file->file, 0, SEEK_END); long length = ftell(file->file); fseek(file->file, at, SEEK_SET);
    return length < 0 ? 0 : (u64)length;
}

void Log(LogLevel level, const char* fmt, ...)
{
#ifndef NDEBUG
    if (level < LogLevel::Warn) return;
    va_list args; va_start(args, fmt); vfprintf(stderr, fmt, args); va_end(args);
#else
    (void)level; (void)fmt;
#endif
}

struct Thread { std::thread thread; };
Thread* Thread_Create(std::function<void()> func) { return new Thread{std::thread(std::move(func))}; }
void Thread_Free(Thread* thread) { if (thread->thread.joinable()) thread->thread.detach(); delete thread; }
void Thread_Wait(Thread* thread) { if (thread->thread.joinable()) thread->thread.join(); }

struct Semaphore { std::mutex lock; std::condition_variable signal; int count = 0; };
Semaphore* Semaphore_Create() { return new Semaphore(); }
void Semaphore_Free(Semaphore* sema) { delete sema; }
void Semaphore_Reset(Semaphore* sema) { std::lock_guard<std::mutex> g(sema->lock); sema->count = 0; }
void Semaphore_Wait(Semaphore* sema)
{
    std::unique_lock<std::mutex> g(sema->lock);
    sema->signal.wait(g, [sema] { return sema->count > 0; });
    sema->count--;
}
bool Semaphore_TryWait(Semaphore* sema, int timeout_ms)
{
    std::unique_lock<std::mutex> g(sema->lock);
    if (!sema->signal.wait_for(g, std::chrono::milliseconds(timeout_ms), [sema] { return sema->count > 0; })) return false;
    sema->count--;
    return true;
}
void Semaphore_Post(Semaphore* sema, int count)
{
    { std::lock_guard<std::mutex> g(sema->lock); sema->count += count; }
    sema->signal.notify_all();
}

struct Mutex { std::mutex lock; };
Mutex* Mutex_Create() { return new Mutex(); }
void Mutex_Free(Mutex* mutex) { delete mutex; }
void Mutex_Lock(Mutex* mutex) { mutex->lock.lock(); }
void Mutex_Unlock(Mutex* mutex) { mutex->lock.unlock(); }
bool Mutex_TryLock(Mutex* mutex) { return mutex->lock.try_lock(); }

void Sleep(u64 usecs) { std::this_thread::sleep_for(std::chrono::microseconds(usecs)); }
u64 GetMSCount() { return (u64)std::chrono::duration_cast<std::chrono::milliseconds>(std::chrono::steady_clock::now().time_since_epoch()).count(); }
u64 GetUSCount() { return (u64)std::chrono::duration_cast<std::chrono::microseconds>(std::chrono::steady_clock::now().time_since_epoch()).count(); }

// Atlas reads save memory directly; nothing is written behind its back.
void WriteNDSSave(const u8*, u32, u32, u32, void*) {}
void WriteGBASave(const u8*, u32, u32, u32, void*) {}
void WriteFirmware(const Firmware&, u32, u32, void*) {}
void WriteDateTime(int, int, int, int, int, int, void*) {}

// No local wireless, internet, camera, microphone, DSi AAC, add-ons or plugins on iPhone yet.
void MP_Begin(void*) {}
void MP_End(void*) {}
int MP_SendPacket(u8*, int, u64, void*) { return 0; }
int MP_RecvPacket(u8*, u64*, void*) { return 0; }
int MP_SendCmd(u8*, int, u64, void*) { return 0; }
int MP_SendReply(u8*, int, u64, u16, void*) { return 0; }
int MP_SendAck(u8*, int, u64, void*) { return 0; }
int MP_RecvHostPacket(u8*, u64*, void*) { return 0; }
u16 MP_RecvReplies(u8*, u64, u16, void*) { return 0; }
int Net_SendPacket(u8*, int, void*) { return 0; }
int Net_RecvPacket(u8*, void*) { return 0; }
void Camera_Start(int, void*) {}
void Camera_Stop(int, void*) {}
void Camera_CaptureFrame(int, u32* frame, int width, int height, bool, void*) { memset(frame, 0, (size_t)width * height * 4); }
void Mic_Start(void*) {}
void Mic_Stop(void*) {}
int Mic_ReadInput(s16*, int, void*) { return 0; }
AACDecoder* AAC_Init() { return nullptr; }
void AAC_DeInit(AACDecoder*) {}
bool AAC_Configure(AACDecoder*, int, int) { return false; }
bool AAC_DecodeFrame(AACDecoder*, const void*, int, void*, int) { return false; }
bool Addon_KeyDown(KeyType, void*) { return false; }
void Addon_RumbleStart(u32, void*) {}
void Addon_RumbleStop(void*) {}
float Addon_MotionQuery(MotionQueryType, void*) { return 0; }
DynamicLibrary* DynamicLibrary_Load(const char*) { return nullptr; }
void DynamicLibrary_Unload(DynamicLibrary*) {}
void* DynamicLibrary_LoadFunction(DynamicLibrary*, const char*) { return nullptr; }
}

extern "C"
{
/// Starts a console with melonDS's built-in BIOS and generated firmware, the cartridge, and an existing save if given.
/// Returns 0 on success, otherwise a negative reason.
int amds_load(const u8* rom, u32 romLength, const u8* save, u32 saveLength, const char* scratchFolder, int sampleRate)
{
    if (console) return -1;
    if (scratchFolder) scratch = scratchFolder;
    NDSCart::NDSCartArgs cartArgs {};
    if (save && saveLength)
    {
        cartArgs.SRAM = std::make_unique<u8[]>(saveLength);
        memcpy(cartArgs.SRAM.get(), save, saveLength);
        cartArgs.SRAMLength = saveLength;
    }
    auto cart = NDSCart::ParseROM(rom, romLength, nullptr, std::move(cartArgs));
    if (!cart) return -2;
    NDSArgs args {};
    args.JIT = std::nullopt; // iOS forbids it; this build has none anyway.
    args.OutputSampleRate = sampleRate;
    console = std::make_unique<NDS>(std::move(args), nullptr);
    console->SetNDSCart(std::move(cart));
    console->Reset();
    console->SetupDirectBoot("game.nds"); // the built-in BIOS cannot boot the DS menu, so start the game directly
    std::time_t now = std::time(nullptr);
    std::tm local {};
    localtime_r(&now, &local);
    console->RTC.SetDateTime(local.tm_year + 1900, local.tm_mon + 1, local.tm_mday, local.tm_hour, local.tm_min, local.tm_sec);
    console->Start();
    return 0;
}

/// Runs one frame. keys: bit set = held, in the DS order A, B, Select, Start, Right, Left, Up, Down, R, L, X, Y.
void amds_run_frame(u32 keys, int touching, int x, int y)
{
    if (!console) return;
    console->SetKeyMask(~keys & 0xFFF);
    if (touching) console->TouchScreen((u16)x, (u16)y); else console->ReleaseScreen();
    console->RunFrame();
}

/// One 256×192 screen of the last finished frame (0 = top, 1 = bottom) as 0xAARRGGBB pixels, or null.
const u32* amds_screen(int which)
{
    if (!console) return nullptr;
    int front = console->GPU.FrontBuffer;
    return console->GPU.Framebuffer[front][which & 1].get();
}

/// Copies up to maxFrames stereo frames of audio; returns how many were copied.
int amds_read_audio(s16* out, int maxFrames) { return console ? console->SPU.ReadOutput(out, maxFrames) : 0; }

/// The cartridge's save memory as the console holds it now; *length is 0 when there is none.
const u8* amds_save(u32* length)
{
    *length = console ? console->GetNDSSaveLength() : 0;
    return console ? console->GetNDSSave() : nullptr;
}

void amds_unload() { console.reset(); }
}
