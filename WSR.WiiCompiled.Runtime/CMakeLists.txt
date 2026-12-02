cmake_minimum_required(VERSION 3.20)
project(WSRWiiRuntime LANGUAGES CXX)

add_library(wsr_wii_runtime STATIC wsr_wii_runtime.cpp)
target_compile_features(wsr_wii_runtime PUBLIC cxx_std_17)
target_include_directories(wsr_wii_runtime PUBLIC ${CMAKE_CURRENT_SOURCE_DIR})

enable_testing()
add_executable(wsr_wii_runtime_tests tests/runtime_tests.cpp)
target_link_libraries(wsr_wii_runtime_tests PRIVATE wsr_wii_runtime)
add_test(NAME wsr_wii_runtime_tests COMMAND wsr_wii_runtime_tests)
