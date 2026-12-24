# 84Key — Windows host.
#
#   cmake -S platform/windows -B build/windows -A x64      (or -A ARM64)
#   cmake --build build/windows --config Release
#   ctest --test-dir build/windows -C Release --output-on-failure
#
# Builds the engine (core/), the platform-neutral output translator and, on
# Windows, Key84Native.dll: the keyboard hook + SendInput host the app loads.
# The translator and its fixture test build everywhere the engine does, so the
# typing logic the Windows app ships is also checked on Linux and macOS.

cmake_minimum_required(VERSION 3.15)
project(key84_windows LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

# Static C runtime for every target: Key84Native.dll ships next to a
# self-contained .NET app and must not depend on a Visual C++ redistributable
# being installed. Set globally, before any target exists, because a static
# library and the executable linking it must agree (LNK2038 otherwise).
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")

# Before add_subdirectory, so the engine's own tests are registered here too.
enable_testing()

# The engine library and its test oracle. core/CMakeLists.txt pins the engine to
# C++14 and carries the MSVC flags it needs (/utf-8, _HAS_STD_BYTE=0) as PUBLIC,
# so everything linking key84_engine inherits them.
add_subdirectory("${CMAKE_CURRENT_SOURCE_DIR}/../../core" core)

set(KEY84_REPO_ROOT "${CMAKE_CURRENT_SOURCE_DIR}/../..")
set(KEY84_CASES_DIR "${KEY84_REPO_ROOT}/core/tests/cases")
set(KEY84_DATA_DIR "${KEY84_REPO_ROOT}/core/data")

# ---- Output translator: no Windows dependency ------------------------------
add_library(key84_translator STATIC
    native/src/Translator.cpp
    native/src/EngineGlobals.cpp)
target_include_directories(key84_translator PUBLIC native/src)
target_link_libraries(key84_translator PUBLIC key84_engine)
if(MSVC)
    target_compile_options(key84_translator PRIVATE /W4)
else()
    target_compile_options(key84_translator PRIVATE -Wall -Wextra)
endif()

add_executable(translator_test tests/translator_test.cpp)
target_link_libraries(translator_test PRIVATE key84_translator)
add_test(NAME translator_test
         COMMAND translator_test "${KEY84_CASES_DIR}" "${KEY84_DATA_DIR}")

# ---- Key84Native.dll: Windows only ----------------------------------------
if(WIN32)
    add_library(Key84Native SHARED
        native/src/Host.cpp
        native/src/SendInputSink.cpp
        native/src/ForegroundContext.cpp)
    target_include_directories(Key84Native PUBLIC native/include)
    target_compile_definitions(Key84Native PRIVATE KEY84_NATIVE_EXPORTS UNICODE _UNICODE)
    target_link_libraries(Key84Native PRIVATE key84_translator user32 advapi32)
    if(MSVC)
        target_compile_options(Key84Native PRIVATE /W4)
    endif()

    add_executable(hook_test tests/hook_test.cpp)
    target_link_libraries(hook_test PRIVATE Key84Native user32)
    target_compile_definitions(hook_test PRIVATE UNICODE _UNICODE _CRT_SECURE_NO_WARNINGS)
    if(MSVC)
        target_compile_options(hook_test PRIVATE /utf-8)
    endif()
    # The DLL has to sit next to the test that loads it.
    add_custom_command(TARGET hook_test POST_BUILD
        COMMAND ${CMAKE_COMMAND} -E copy_if_different
                $<TARGET_FILE:Key84Native> $<TARGET_FILE_DIR:hook_test>)
    add_test(NAME hook_test
             COMMAND hook_test "${KEY84_CASES_DIR}" "${KEY84_DATA_DIR}")
    # Exit code 77 = no interactive desktop to type into: reported as skipped,
    # never as passed.
    set_tests_properties(hook_test PROPERTIES SKIP_RETURN_CODE 77 TIMEOUT 600)
endif()
