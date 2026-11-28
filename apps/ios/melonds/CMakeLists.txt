# Builds melonDS 1.1 (upstream/melonDS, GPL-3.0, unmodified) for the iPhone app: the core with its interpreter only
# (iOS forbids JIT), the software renderer (no OpenGL), no GDB stub and no Qt front end. AtlasMelonDS.cpp is Atlas's
# small front end: melonDS's Platform layer plus a C interface for P/Invoke. build.sh merges everything into one archive.
cmake_minimum_required(VERSION 3.20)
project(atlas_melonds C CXX)
set(CMAKE_CXX_STANDARD 17)
set(ENABLE_JIT OFF CACHE BOOL "" FORCE)
set(ENABLE_OGLRENDERER OFF CACHE BOOL "" FORCE)
set(ENABLE_GDBSTUB OFF CACHE BOOL "" FORCE)
set(BUILD_QT_SDL OFF CACHE BOOL "" FORCE)
set(ENABLE_LTO_RELEASE OFF CACHE BOOL "" FORCE)
set(USE_VCPKG OFF CACHE BOOL "" FORCE)
add_subdirectory(../../../upstream/melonDS melonds EXCLUDE_FROM_ALL)
# mGBA bundles the same blip_buf audio library; rename melonDS's copy (everywhere it is compiled and called) so both
# static cores link into one app without duplicate symbols.
target_compile_definitions(core PRIVATE blip_add_delta=amds_blip_add_delta blip_add_delta_fast=amds_blip_add_delta_fast blip_clear=amds_blip_clear blip_clocks_needed=amds_blip_clocks_needed blip_delete=amds_blip_delete blip_end_frame=amds_blip_end_frame blip_new=amds_blip_new blip_read_samples=amds_blip_read_samples blip_samples_avail=amds_blip_samples_avail blip_set_rates=amds_blip_set_rates)
add_library(atlas_melonds STATIC AtlasMelonDS.cpp)
target_link_libraries(atlas_melonds PRIVATE core)
