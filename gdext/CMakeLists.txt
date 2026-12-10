# GDExtension Bridge: links libnh.a (the Core) + bridge/nhbridge.o into a dylib
# that the Godot project in game/ loads. Build with gdext/build.sh.
cmake_minimum_required(VERSION 3.17)
project(nethack_gdext LANGUAGES C CXX)

set(ROOT ${CMAKE_CURRENT_SOURCE_DIR}/..)
add_subdirectory(${ROOT}/third_party/godot-cpp godot-cpp)

add_library(nethack SHARED src/nethack_bridge.cpp src/register_types.cpp)
target_include_directories(nethack PRIVATE ${ROOT}/bridge)
# The Core: macOS links the in-tree libnh.a + nhbridge.o; gdext/build-ios.sh passes its own
# libnh.a (bridge included) as NETHACK_CORE_LIBS.
set(NETHACK_CORE_LIBS "${ROOT}/bridge/nhbridge.o;${ROOT}/third_party/NetHack/src/libnh.a"
    CACHE STRING "Core objects/archives linked into the extension")
set(NETHACK_OUT_DIR "${ROOT}/game/bin" CACHE PATH "Where the extension library goes")
target_link_libraries(nethack PRIVATE godot-cpp ${NETHACK_CORE_LIBS} z m)
get_target_property(GODOTCPP_SUFFIX godot-cpp GODOTCPP_SUFFIX)
set_target_properties(nethack PROPERTIES
    CXX_STANDARD 17
    CXX_EXTENSIONS OFF
    PREFIX "lib"
    OUTPUT_NAME "nethack${GODOTCPP_SUFFIX}"
    LIBRARY_OUTPUT_DIRECTORY "$<1:${NETHACK_OUT_DIR}>")
