cmake_minimum_required(VERSION 3.24)

# Lumen Whisper Worker buduje się na źródłach whisper.cpp wskazanych przez
# WHISPER_CPP_DIR (domyślnie ../../whisper.cpp obok tego katalogu).
# Skrypt scripts/fetch-whisper.ps1 pobiera źródła i wywołuje ten plik.

project(lumen-whisper LANGUAGES C CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_C_STANDARD 11)

get_filename_component(WHISPER_CPP_DIR "${CMAKE_CURRENT_LIST_DIR}/../whisper.cpp" ABSOLUTE)
if(NOT EXISTS "${WHISPER_CPP_DIR}/CMakeLists.txt")
    message(FATAL_ERROR "Brak źródeł whisper.cpp w ${WHISPER_CPP_DIR}. Uruchom scripts/fetch-whisper.ps1.")
endif()

set(WHISPER_BUILD_IS_DEV OFF CACHE BOOL "" FORCE)
set(WHISPER_BUILD_TESTS OFF CACHE BOOL "" FORCE)
set(WHISPER_BUILD_EXAMPLES OFF CACHE BOOL "" FORCE)
set(WHISPER_BUILD_SERVER OFF CACHE BOOL "" FORCE)
set(BUILD_SHARED_LIBS OFF CACHE BOOL "" FORCE)

add_subdirectory("${WHISPER_CPP_DIR}" "${CMAKE_CURRENT_BINARY_DIR}/whisper.cpp" EXCLUDE_FROM_ALL)

add_executable(lumen-whisper main.cpp)

if(NOT MSVC)
    target_compile_options(lumen-whisper PRIVATE -O2)
endif()

target_link_libraries(lumen-whisper PRIVATE whisper)

# Statyczne linkowanie runtime MinGW, żeby nie trzeba było dokładać DLL-i.
if(MINGW)
    target_link_options(lumen-whisper PRIVATE
        -static
        -static-libgcc
        -static-libstdc++
    )
endif()

if(WIN32)
    set_target_properties(lumen-whisper PROPERTIES OUTPUT_NAME "lumen-whisper")
endif()
