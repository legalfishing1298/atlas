# Builds mGBA's own libretro core (upstream/mgba, pinned 0.10.5, MPL-2.0) as a static library for the iPhone app.
# iOS cannot load downloaded code, so the emulator is compiled into Atlas. Upstream is used unmodified: its libretro
# target is configured as usual, and the same sources are archived statically for P/Invoke through "__Internal".
cmake_minimum_required(VERSION 3.20)
project(atlas_mgba C)
set(BUILD_LIBRETRO ON CACHE BOOL "" FORCE)
set(SKIP_LIBRARY ON CACHE BOOL "" FORCE)
foreach(off BUILD_QT BUILD_SDL BUILD_GL BUILD_GLES2 BUILD_GLES3 BUILD_PERF BUILD_TEST BUILD_SUITE BUILD_CINEMA BUILD_EXAMPLE
    BUILD_PYTHON BUILD_UPDATER BUILD_DOCGEN USE_FFMPEG USE_ZLIB USE_MINIZIP USE_LIBZIP USE_PNG USE_LZMA USE_SQLITE3
    USE_ELF USE_LUA USE_JSON_C USE_EDITLINE USE_DISCORD_RPC USE_EPOXY USE_DEBUGGERS USE_GDB_STUB ENABLE_SCRIPTING
    ENABLE_GDB_STUB USE_FREETYPE)
  set(${off} OFF CACHE BOOL "" FORCE)
endforeach()
add_subdirectory(../../../upstream/mgba mgba EXCLUDE_FROM_ALL)
get_target_property(core_sources mgba_libretro SOURCES)
get_target_property(core_definitions mgba_libretro COMPILE_DEFINITIONS)
get_target_property(core_includes mgba_libretro INCLUDE_DIRECTORIES)
# Feature switches (GBA, GB, ...) and include paths are set for the whole upstream directory, not on the target.
get_directory_property(dir_definitions DIRECTORY ../../../upstream/mgba COMPILE_DEFINITIONS)
get_directory_property(dir_includes DIRECTORY ../../../upstream/mgba INCLUDE_DIRECTORIES)
get_directory_property(dir_options DIRECTORY ../../../upstream/mgba COMPILE_OPTIONS)
add_library(atlas_mgba STATIC ${core_sources})
target_compile_definitions(atlas_mgba PRIVATE ${dir_definitions})
target_include_directories(atlas_mgba PRIVATE ${dir_includes})
if(dir_options)
  target_compile_options(atlas_mgba PRIVATE ${dir_options})
endif()
target_compile_definitions(atlas_mgba PRIVATE ${core_definitions})
if(core_includes)
  target_include_directories(atlas_mgba PRIVATE ${core_includes})
endif()
add_dependencies(atlas_mgba mgba-version-info)
