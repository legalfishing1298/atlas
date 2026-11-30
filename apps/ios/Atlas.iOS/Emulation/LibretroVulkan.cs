using System.Runtime.InteropServices;

namespace Atlas.iOS.Emulation;

/// <summary>
/// The frontend half of libretro's Vulkan hardware rendering (libretro.h: retro_hw_render_interface_vulkan, version 5, and
/// the context negotiation interface, versions 1 and 2), over MoltenVK. The core draws on the GPU and hands Atlas one image
/// per frame; Atlas copies it back to memory, so the player shows it like any software frame.
/// </summary>
public sealed unsafe class LibretroVulkan : IDisposable
{
    private const uint QueueFamilyIgnored = ~0u;

    // ---------- libretro structures ----------
    [StructLayout(LayoutKind.Sequential)]
    public struct HwRenderCallback
    {
        public int ContextType; // 6 = Vulkan
        public nint ContextReset, GetCurrentFramebuffer, GetProcAddress;
        public byte Depth, Stencil, BottomLeftOrigin;
        public uint VersionMajor, VersionMinor;
        public byte CacheContext;
        public nint ContextDestroy;
        public byte DebugContext;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Negotiation
    {
        public int InterfaceType; // 0 = Vulkan
        public uint InterfaceVersion;
        public nint GetApplicationInfo, CreateDevice, DestroyDevice, CreateInstance, CreateDevice2;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct VulkanContext { public nint Gpu, Device, Queue; public uint QueueFamily; public nint PresentationQueue; public uint PresentationQueueFamily; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RenderInterface
    {
        public int InterfaceType; public uint InterfaceVersion;
        public nint Handle, Instance, Gpu, Device, GetDeviceProcAddr, GetInstanceProcAddr, Queue;
        public uint QueueIndex;
        public nint SetImage, GetSyncIndex, GetSyncIndexMask, SetCommandBuffers, WaitSyncIndex, LockQueue, UnlockQueue, SetSignalSemaphore;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ImageViewCreateInfo
    {
        public int SType; public nint Next; public uint Flags; public nint Image; public int ViewType, Format;
        public int R, G, B, A; public uint Aspect, BaseMip, MipCount, BaseLayer, LayerCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RetroImage { public nint ImageView; public int ImageLayout; public ImageViewCreateInfo CreateInfo; }

    // ---------- Vulkan structures (only what Atlas uses) ----------
    [StructLayout(LayoutKind.Sequential)] private struct ApplicationInfo { public int SType; public nint Next; public byte* AppName; public uint AppVersion; public byte* EngineName; public uint EngineVersion, ApiVersion; }
    [StructLayout(LayoutKind.Sequential)] private struct InstanceCreateInfo { public int SType; public nint Next; public uint Flags; public ApplicationInfo* App; public uint LayerCount; public byte** Layers; public uint ExtensionCount; public byte** Extensions; }
    [StructLayout(LayoutKind.Sequential)] private struct QueueFamilyProperties { public uint Flags, Count, TimestampBits, W, H, D; }
    [StructLayout(LayoutKind.Sequential)] private struct DeviceQueueCreateInfo { public int SType; public nint Next; public uint Flags, Family, Count; public float* Priorities; }
    [StructLayout(LayoutKind.Sequential)] private struct DeviceCreateInfo { public int SType; public nint Next; public uint Flags, QueueCount; public DeviceQueueCreateInfo* Queues; public uint LayerCount; public byte** Layers; public uint ExtensionCount; public byte** Extensions; public nint Features; }
    [StructLayout(LayoutKind.Sequential)] private struct BufferCreateInfo { public int SType; public nint Next; public uint Flags; public ulong Size; public uint Usage, Sharing, FamilyCount; public uint* Families; }
    [StructLayout(LayoutKind.Sequential)] private struct MemoryRequirements { public ulong Size, Alignment; public uint TypeBits; }
    [StructLayout(LayoutKind.Sequential)] private struct MemoryAllocateInfo { public int SType; public nint Next; public ulong Size; public uint TypeIndex; }
    [StructLayout(LayoutKind.Sequential)] private struct CommandPoolCreateInfo { public int SType; public nint Next; public uint Flags, Family; }
    [StructLayout(LayoutKind.Sequential)] private struct CommandBufferAllocateInfo { public int SType; public nint Next; public nint Pool; public uint Level, Count; }
    [StructLayout(LayoutKind.Sequential)] private struct CommandBufferBeginInfo { public int SType; public nint Next; public uint Flags; public nint Inheritance; }
    [StructLayout(LayoutKind.Sequential)] private struct ImageMemoryBarrier { public int SType; public nint Next; public uint SrcAccess, DstAccess; public int OldLayout, NewLayout; public uint SrcFamily, DstFamily; public nint Image; public uint Aspect, BaseMip, MipCount, BaseLayer, LayerCount; }
    [StructLayout(LayoutKind.Sequential)] private struct BufferImageCopy { public ulong Offset; public uint RowLength, ImageHeight; public uint Aspect, Mip, BaseLayer, LayerCount; public int X, Y, Z; public uint W, H, D; }
    [StructLayout(LayoutKind.Sequential)] private struct SubmitInfo { public int SType; public nint Next; public uint WaitCount; public nint* Waits; public uint* WaitStages; public uint CommandCount; public nint* Commands; public uint SignalCount; public nint* Signals; }
    [StructLayout(LayoutKind.Sequential)] private struct FenceCreateInfo { public int SType; public nint Next; public uint Flags; }

    // ---------- state ----------
    private static LibretroVulkan? current;
    private readonly nint moltenVK;
    private readonly delegate* unmanaged<nint, byte*, nint> getInstanceProcAddr;
    private nint instance, gpu, device, queue, pool, command, fence, buffer, memory;
    private uint family;
    private ulong bufferSize;
    private byte* mapped;
    private bool deviceFromCore;
    private Negotiation* negotiation;
    private RenderInterface* render;
    private readonly object queueLock = new();
    private RetroImage image;
    private bool hasImage;
    private readonly List<nint> waitSemaphores = [], pendingCommands = [];
    private nint signalSemaphore;
    private byte[] frame = [];

    /// <summary>MoltenVK as shipped with the Switch engine (apps/ios/ryujinx/build.sh), or null when this build has none.</summary>
    public static string? Library
    {
        get
        {
            var folder = Foundation.NSBundle.MainBundle.PrivateFrameworksPath;
            var path = folder is null ? null : Path.Combine(folder, "RyujinxLibrary.framework", "libMoltenVK.dylib");
            return path is not null && File.Exists(path) ? path : null;
        }
    }

    public LibretroVulkan()
    {
        moltenVK = NativeLibrary.Load(Library ?? throw new InvalidOperationException("This Atlas build has no Vulkan (MoltenVK)."));
        getInstanceProcAddr = (delegate* unmanaged<nint, byte*, nint>)NativeLibrary.GetExport(moltenVK, "vkGetInstanceProcAddr");
    }

    private nint Instance(string name) { var n = Marshal.StringToCoTaskMemUTF8(name); try { return getInstanceProcAddr(instance, (byte*)n); } finally { Marshal.FreeCoTaskMem(n); } }
    private nint Proc(string name) { var p = Instance(name); return p != 0 ? p : throw new InvalidOperationException($"Vulkan has no {name}."); }

    private static void Check(int result, string what) { if (result != 0) throw new InvalidOperationException($"Vulkan {what} failed ({result})."); }

    /// <summary>The core's negotiation interface (environment 43); it may create the device itself.</summary>
    public void Negotiate(Negotiation* offered) => negotiation = offered;

    /// <summary>Creates the instance and device, through the core's negotiation interface where it offers one.</summary>
    public void Create()
    {
        current = this;
        var name = Marshal.StringToCoTaskMemUTF8("Atlas");
        var app = new ApplicationInfo { SType = 0, AppName = (byte*)name, EngineName = (byte*)name, ApiVersion = (1u << 22) | (1u << 12) }; // 1.1
        if (negotiation != null && negotiation->GetApplicationInfo != 0)
        {
            var offered = ((delegate* unmanaged<ApplicationInfo*>)negotiation->GetApplicationInfo)();
            if (offered != null) app = *offered;
        }
        if (negotiation != null && negotiation->InterfaceVersion >= 2 && negotiation->CreateInstance != 0)
            instance = ((delegate* unmanaged<nint, ApplicationInfo*, delegate* unmanaged<nint, InstanceCreateInfo*, nint>, nint, nint>)negotiation->CreateInstance)(
                (nint)getInstanceProcAddr, &app, &CreateInstanceWrapper, 0);
        else
        {
            var info = new InstanceCreateInfo { SType = 1, App = &app };
            nint made;
            Check(((delegate* unmanaged<InstanceCreateInfo*, nint, nint*, int>)Proc("vkCreateInstance"))(&info, 0, &made), "instance");
            instance = made;
        }
        Marshal.FreeCoTaskMem(name);
        if (instance == 0) throw new InvalidOperationException("Vulkan instance could not be created.");

        uint count = 1; nint first;
        Check(((delegate* unmanaged<nint, uint*, nint*, int>)Proc("vkEnumeratePhysicalDevices"))(instance, &count, &first), "GPU list");
        gpu = first;

        var context = new VulkanContext();
        if (negotiation != null && negotiation->InterfaceVersion >= 2 && negotiation->CreateDevice2 != 0
            && ((delegate* unmanaged<VulkanContext*, nint, nint, nint, nint, delegate* unmanaged<nint, nint, DeviceCreateInfo*, nint>, nint, byte>)negotiation->CreateDevice2)(
                &context, instance, gpu, 0, (nint)getInstanceProcAddr, &CreateDeviceWrapper, 0) != 0)
            deviceFromCore = true;
        else if (negotiation != null && negotiation->CreateDevice != 0
            && ((delegate* unmanaged<VulkanContext*, nint, nint, nint, nint, byte**, uint, byte**, uint, nint, byte>)negotiation->CreateDevice)(
                &context, instance, gpu, 0, (nint)getInstanceProcAddr, null, 0, null, 0, 0) != 0)
            deviceFromCore = true;
        if (deviceFromCore) { gpu = context.Gpu != 0 ? context.Gpu : gpu; device = context.Device; queue = context.Queue; family = context.QueueFamily; }
        else CreateOwnDevice();

        Console.WriteLine($"[Atlas player] Vulkan ready on MoltenVK (device from {(deviceFromCore ? "the core" : "Atlas")}, queue family {family})");
        var poolInfo = new CommandPoolCreateInfo { SType = 39, Flags = 2, Family = family }; // reset individual buffers
        nint made2;
        Check(((delegate* unmanaged<nint, CommandPoolCreateInfo*, nint, nint*, int>)Proc("vkCreateCommandPool"))(device, &poolInfo, 0, &made2), "command pool");
        pool = made2;
        var allocate = new CommandBufferAllocateInfo { SType = 40, Pool = pool, Level = 0, Count = 1 };
        nint made3;
        Check(((delegate* unmanaged<nint, CommandBufferAllocateInfo*, nint*, int>)Proc("vkAllocateCommandBuffers"))(device, &allocate, &made3), "command buffer");
        command = made3;
        var fenceInfo = new FenceCreateInfo { SType = 8 };
        nint made4;
        Check(((delegate* unmanaged<nint, FenceCreateInfo*, nint, nint*, int>)Proc("vkCreateFence"))(device, &fenceInfo, 0, &made4), "fence");
        fence = made4;

        render = (RenderInterface*)NativeMemory.AllocZeroed((nuint)sizeof(RenderInterface));
        *render = new RenderInterface
        {
            InterfaceType = 0, InterfaceVersion = 5, Handle = 1, Instance = instance, Gpu = gpu, Device = device,
            GetDeviceProcAddr = Proc("vkGetDeviceProcAddr"), GetInstanceProcAddr = (nint)getInstanceProcAddr, Queue = queue, QueueIndex = family,
            SetImage = (nint)(delegate* unmanaged<nint, RetroImage*, uint, nint*, uint, void>)&SetImageCallback,
            GetSyncIndex = (nint)(delegate* unmanaged<nint, uint>)&SyncIndex,
            GetSyncIndexMask = (nint)(delegate* unmanaged<nint, uint>)&SyncIndexMask,
            SetCommandBuffers = (nint)(delegate* unmanaged<nint, uint, nint*, void>)&SetCommandBuffersCallback,
            WaitSyncIndex = (nint)(delegate* unmanaged<nint, void>)&WaitSync,
            LockQueue = (nint)(delegate* unmanaged<nint, void>)&Lock,
            UnlockQueue = (nint)(delegate* unmanaged<nint, void>)&Unlock,
            SetSignalSemaphore = (nint)(delegate* unmanaged<nint, nint, void>)&SetSignal,
        };
    }

    /// <summary>The interface the core reads with GET_HW_RENDER_INTERFACE (environment 41).</summary>
    public nint Interface => (nint)render;

    /// <summary>A device with one graphics queue, for a core that leaves device creation to the frontend.</summary>
    private void CreateOwnDevice()
    {
        uint count = 0;
        var families = (delegate* unmanaged<nint, uint*, QueueFamilyProperties*, void>)Proc("vkGetPhysicalDeviceQueueFamilyProperties");
        families(gpu, &count, null);
        var list = stackalloc QueueFamilyProperties[(int)Math.Max(count, 1)];
        families(gpu, &count, list);
        family = 0;
        for (uint i = 0; i < count; i++) if ((list[i].Flags & 1) != 0) { family = i; break; } // graphics
        var priority = 1f;
        var queueInfo = new DeviceQueueCreateInfo { SType = 2, Family = family, Count = 1, Priorities = &priority };
        var info = new DeviceCreateInfo { SType = 3, QueueCount = 1, Queues = &queueInfo };
        nint made;
        Check(((delegate* unmanaged<nint, DeviceCreateInfo*, nint, nint*, int>)Proc("vkCreateDevice"))(gpu, &info, 0, &made), "device");
        device = made;
        nint q;
        ((delegate* unmanaged<nint, uint, uint, nint*, void>)Proc("vkGetDeviceQueue"))(device, family, 0, &q);
        queue = q;
    }

    [UnmanagedCallersOnly]
    private static nint CreateInstanceWrapper(nint opaque, InstanceCreateInfo* info)
    {
        var self = current!;
        nint made;
        var result = ((delegate* unmanaged<InstanceCreateInfo*, nint, nint*, int>)self.Proc("vkCreateInstance"))(info, 0, &made);
        return result == 0 ? made : 0;
    }

    [UnmanagedCallersOnly]
    private static nint CreateDeviceWrapper(nint gpu, nint opaque, DeviceCreateInfo* info)
    {
        var self = current!;
        nint made;
        var result = ((delegate* unmanaged<nint, DeviceCreateInfo*, nint, nint*, int>)self.Proc("vkCreateDevice"))(gpu, info, 0, &made);
        return result == 0 ? made : 0;
    }

    [UnmanagedCallersOnly]
    private static void SetImageCallback(nint handle, RetroImage* image, uint semaphores, nint* list, uint sourceFamily)
    {
        var self = current;
        if (self is null || image == null) return;
        self.image = *image; self.hasImage = true;
        self.waitSemaphores.Clear();
        for (var i = 0; i < semaphores; i++) self.waitSemaphores.Add(list[i]);
    }
    [UnmanagedCallersOnly] private static uint SyncIndex(nint handle) => 0;
    [UnmanagedCallersOnly] private static uint SyncIndexMask(nint handle) => 1; // one frame in flight: Atlas waits for every frame
    [UnmanagedCallersOnly]
    private static void SetCommandBuffersCallback(nint handle, uint count, nint* buffers)
    {
        var self = current;
        if (self is null) return;
        self.pendingCommands.Clear();
        for (var i = 0; i < count; i++) self.pendingCommands.Add(buffers[i]);
    }
    [UnmanagedCallersOnly] private static void WaitSync(nint handle) { }
    [UnmanagedCallersOnly] private static void Lock(nint handle) { if (current is { } self) Monitor.Enter(self.queueLock); }
    [UnmanagedCallersOnly] private static void Unlock(nint handle) { if (current is { } self && Monitor.IsEntered(self.queueLock)) Monitor.Exit(self.queueLock); }
    [UnmanagedCallersOnly] private static void SetSignal(nint handle, nint semaphore) { if (current is { } self) self.signalSemaphore = semaphore; }

    private void EnsureBuffer(ulong size)
    {
        if (size <= bufferSize) return;
        FreeBuffer();
        var info = new BufferCreateInfo { SType = 12, Size = size, Usage = 2 }; // transfer destination
        nint made;
        Check(((delegate* unmanaged<nint, BufferCreateInfo*, nint, nint*, int>)Proc("vkCreateBuffer"))(device, &info, 0, &made), "buffer");
        buffer = made;
        MemoryRequirements needs;
        ((delegate* unmanaged<nint, nint, MemoryRequirements*, void>)Proc("vkGetBufferMemoryRequirements"))(device, buffer, &needs);
        var properties = stackalloc byte[1024];
        ((delegate* unmanaged<nint, byte*, void>)Proc("vkGetPhysicalDeviceMemoryProperties"))(gpu, properties);
        var types = *(uint*)properties;
        uint chosen = uint.MaxValue;
        for (uint i = 0; i < types; i++)
        {
            var flags = *(uint*)(properties + 4 + i * 8);
            if ((needs.TypeBits & (1u << (int)i)) != 0 && (flags & 6) == 6) { chosen = i; break; } // host visible and coherent
        }
        if (chosen == uint.MaxValue) throw new InvalidOperationException("Vulkan has no memory the CPU can read.");
        var allocate = new MemoryAllocateInfo { SType = 5, Size = needs.Size, TypeIndex = chosen };
        nint mem;
        Check(((delegate* unmanaged<nint, MemoryAllocateInfo*, nint, nint*, int>)Proc("vkAllocateMemory"))(device, &allocate, 0, &mem), "memory");
        memory = mem;
        Check(((delegate* unmanaged<nint, nint, nint, ulong, int>)Proc("vkBindBufferMemory"))(device, buffer, memory, 0), "bind");
        void* data;
        Check(((delegate* unmanaged<nint, nint, ulong, ulong, uint, void**, int>)Proc("vkMapMemory"))(device, memory, 0, size, 0, &data), "map");
        mapped = (byte*)data;
        bufferSize = size;
    }

    private void FreeBuffer()
    {
        if (memory != 0) { ((delegate* unmanaged<nint, nint, void>)Proc("vkUnmapMemory"))(device, memory); ((delegate* unmanaged<nint, nint, nint, void>)Proc("vkFreeMemory"))(device, memory, 0); memory = 0; }
        if (buffer != 0) { ((delegate* unmanaged<nint, nint, nint, void>)Proc("vkDestroyBuffer"))(device, buffer, 0); buffer = 0; }
        bufferSize = 0; mapped = null;
    }

    /// <summary>
    /// Copies the image the core last handed over into memory as 0xAARRGGBB words, waiting for the GPU. Returns null when
    /// the core has not drawn yet.
    /// </summary>
    public byte[]? ReadBack(int width, int height)
    {
        if (!hasImage || width <= 0 || height <= 0) return null;
        var size = (ulong)width * (ulong)height * 4;
        EnsureBuffer(size);
        lock (queueLock)
        {
            var reset = (delegate* unmanaged<nint, uint, int>)Proc("vkResetCommandBuffer");
            Check(reset(command, 0), "reset");
            var begin = new CommandBufferBeginInfo { SType = 42, Flags = 1 }; // one time
            Check(((delegate* unmanaged<nint, CommandBufferBeginInfo*, int>)Proc("vkBeginCommandBuffer"))(command, &begin), "begin");
            var range = image.CreateInfo;
            var layers = Math.Max(range.LayerCount == uint.MaxValue ? 1 : range.LayerCount, 1);
            var barrier = (delegate* unmanaged<nint, uint, uint, uint, uint, nint, uint, nint, uint, ImageMemoryBarrier*, void>)Proc("vkCmdPipelineBarrier");
            var toCopy = new ImageMemoryBarrier
            {
                SType = 45, SrcAccess = 0x100 | 0x20, DstAccess = 0x800, OldLayout = image.ImageLayout, NewLayout = 6, // TRANSFER_SRC_OPTIMAL
                SrcFamily = QueueFamilyIgnored, DstFamily = QueueFamilyIgnored, Image = range.Image, Aspect = 1, BaseMip = range.BaseMip, MipCount = 1,
                BaseLayer = range.BaseLayer, LayerCount = layers,
            };
            barrier(command, 0x10000, 0x1000, 0, 0, 0, 0, 0, 1, &toCopy); // all commands → transfer
            var region = new BufferImageCopy { Aspect = 1, Mip = range.BaseMip, BaseLayer = range.BaseLayer, LayerCount = 1, W = (uint)width, H = (uint)height, D = 1 };
            ((delegate* unmanaged<nint, nint, int, nint, uint, BufferImageCopy*, void>)Proc("vkCmdCopyImageToBuffer"))(command, range.Image, 6, buffer, 1, &region);
            var back = toCopy with { SrcAccess = 0x800, DstAccess = 0x20 | 0x100, OldLayout = 6, NewLayout = image.ImageLayout };
            barrier(command, 0x1000, 0x10000, 0, 0, 0, 0, 0, 1, &back);
            Check(((delegate* unmanaged<nint, int>)Proc("vkEndCommandBuffer"))(command), "end");

            var commands = new List<nint>(pendingCommands) { command };
            var waits = waitSemaphores.ToArray();
            var stages = Enumerable.Repeat(0x10000u, waits.Length).ToArray(); // all commands
            var cmds = commands.ToArray();
            var signal = signalSemaphore;
            fixed (nint* w = waits) fixed (uint* s = stages) fixed (nint* c = cmds)
            {
                var submit = new SubmitInfo { SType = 4, WaitCount = (uint)waits.Length, Waits = w, WaitStages = s, CommandCount = (uint)cmds.Length, Commands = c, SignalCount = signal != 0 ? 1u : 0, Signals = &signal };
                Check(((delegate* unmanaged<nint, uint, SubmitInfo*, nint, int>)Proc("vkQueueSubmit"))(queue, 1, &submit, fence), "submit");
            }
            pendingCommands.Clear(); waitSemaphores.Clear(); signalSemaphore = 0;
            var f = fence;
            Check(((delegate* unmanaged<nint, uint, nint*, uint, ulong, int>)Proc("vkWaitForFences"))(device, 1, &f, 1, 2_000_000_000), "wait");
            Check(((delegate* unmanaged<nint, uint, nint*, int>)Proc("vkResetFences"))(device, 1, &f), "fence reset");
        }
        if (frame.Length != (int)size) frame = new byte[size];
        // RGBA formats (37, 43) are swapped to BGRA, which is 0xAARRGGBB in memory; BGRA formats (44, 50) copy as they are.
        var rgba = image.CreateInfo.Format is 37 or 43;
        fixed (byte* o = frame)
        {
            if (!rgba) Buffer.MemoryCopy(mapped, o, frame.Length, frame.Length);
            else for (var i = 0; i < frame.Length; i += 4) { o[i] = mapped[i + 2]; o[i + 1] = mapped[i + 1]; o[i + 2] = mapped[i]; o[i + 3] = 255; }
        }
        return frame;
    }

    public void Dispose()
    {
        if (device != 0)
        {
            ((delegate* unmanaged<nint, int>)Proc("vkDeviceWaitIdle"))(device);
            FreeBuffer();
            if (fence != 0) ((delegate* unmanaged<nint, nint, nint, void>)Proc("vkDestroyFence"))(device, fence, 0);
            if (pool != 0) ((delegate* unmanaged<nint, nint, nint, void>)Proc("vkDestroyCommandPool"))(device, pool, 0);
            if (deviceFromCore && negotiation != null && negotiation->DestroyDevice != 0) ((delegate* unmanaged<void>)negotiation->DestroyDevice)();
            ((delegate* unmanaged<nint, nint, void>)Proc("vkDestroyDevice"))(device, 0);
            device = 0;
        }
        if (instance != 0) { ((delegate* unmanaged<nint, nint, void>)Proc("vkDestroyInstance"))(instance, 0); instance = 0; }
        if (render != null) { NativeMemory.Free(render); render = null; }
        if (current == this) current = null;
    }
}
