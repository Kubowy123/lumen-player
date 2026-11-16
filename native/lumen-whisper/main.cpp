// Lumen Whisper Worker
// Minimalny proces roboczy whisper.cpp sterowany strumieniem binarnym po stdin.
// Wyniki (JSON Lines) trafiają na stdout. Model ładowany jest raz, na starcie.
//
// Protokół wejścia (little-endian):
//   nagłówek 24 B: int32 typ, int32 flagi, int64 idZadania, int32 liczbaProbek, int32 jezykId
//     typ 1 = TRANSCRIBE  -> po nagłówku liczbaProbek * int16 (16 kHz, mono)
//     typ 2 = SET_LANGUAGE-> po nagłówku kod języka (np. "pl"), 0 bajtów = auto
//     typ 3 = SHUTDOWN
//
// Wyjście: jedna linia JSON na zdarzenie:
//   {"event":"ready","threads":N,"model":"..."}
//   {"event":"result","id":N,"lang":"pl","elapsedMs":123,"skipped":false,
//    "segments":[{"t0":0,"t1":1200,"text":"..."}]}
//   {"event":"error","id":N,"message":"..."}
//   {"event":"fatal","message":"..."}

#include "whisper.h"

#include <algorithm>
#include <chrono>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <string>
#include <thread>
#include <vector>

#ifdef _WIN32
#include <fcntl.h>
#include <io.h>
#endif

namespace {

constexpr int32_t kSampleRate = 16000;

enum RequestType : int32_t {
    kTranscribe = 1,
    kSetLanguage = 2,
    kShutdown = 3,
};

struct Header {
    int32_t type = 0;
    int32_t flags = 0;
    int64_t requestId = 0;
    int32_t sampleCount = 0;
    int32_t languageId = -1;
};

std::string JsonEscape(const char* text)
{
    std::string out;
    if (text == nullptr) return out;
    out.reserve(std::strlen(text) + 8);
    for (const unsigned char* p = reinterpret_cast<const unsigned char*>(text); *p != 0; ++p) {
        switch (*p) {
        case '"': out += "\\\""; break;
        case '\\': out += "\\\\"; break;
        case '\n': out += "\\n"; break;
        case '\r': out += "\\r"; break;
        case '\t': out += "\\t"; break;
        default:
            if (*p < 0x20) {
                char buf[8];
                std::snprintf(buf, sizeof(buf), "\\u%04x", static_cast<unsigned>(*p));
                out += buf;
            } else {
                out += static_cast<char>(*p);
            }
            break;
        }
    }
    return out;
}

void Emit(const std::string& line)
{
    std::fwrite(line.data(), 1, line.size(), stdout);
    std::fputc('\n', stdout);
    std::fflush(stdout);
}

void EmitFatal(const std::string& message)
{
    Emit("{\"event\":\"fatal\",\"message\":\"" + JsonEscape(message.c_str()) + "\"}");
}

bool ReadExact(void* destination, std::size_t bytes)
{
    auto* target = static_cast<unsigned char*>(destination);
    std::size_t done = 0;
    while (done < bytes) {
        const std::size_t read = std::fread(target + done, 1, bytes - done, stdin);
        if (read == 0) return false;
        done += read;
    }
    return true;
}

void PrintUsage()
{
    std::fprintf(stderr,
        "lumen-whisper --model <sciezka> [--threads N] [--language auto|pl|en|...]\n");
}

} // namespace

int main(int argc, char** argv)
{
#ifdef _WIN32
    _setmode(_fileno(stdin), _O_BINARY);
    _setmode(_fileno(stdout), _O_BINARY);
#endif

    std::string modelPath;
    std::string language = "auto";
    bool autoDetect = true;
    int threads = std::max(1, static_cast<int>(std::thread::hardware_concurrency() / 2));

    for (int i = 1; i < argc; ++i) {
        const std::string arg = argv[i] == nullptr ? "" : argv[i];
        if (arg == "--model" && i + 1 < argc) {
            modelPath = argv[++i];
        } else if (arg == "--threads" && i + 1 < argc) {
            threads = std::max(1, std::atoi(argv[++i]));
        } else if (arg == "--language" && i + 1 < argc) {
            language = argv[++i];
        } else if (arg == "--help" || arg == "-h") {
            PrintUsage();
            return 0;
        }
    }

    if (modelPath.empty()) {
        PrintUsage();
        EmitFatal("Brak ścieżki modelu (--model).");
        return 2;
    }

    autoDetect = language.empty() || language == "auto";
    if (autoDetect) language = "auto";

    whisper_context_params contextParams = whisper_context_default_params();
    contextParams.use_gpu = false;
    contextParams.flash_attn = false;

    whisper_context* context = whisper_init_from_file_with_params(modelPath.c_str(), contextParams);
    if (context == nullptr) {
        EmitFatal("Nie można wczytać modelu whisper: " + modelPath);
        return 3;
    }

    Emit("{\"event\":\"ready\",\"threads\":" + std::to_string(threads) +
         ",\"model\":\"" + JsonEscape(modelPath.c_str()) + "\"}");

    std::vector<int16_t> pcm;
    std::vector<float> samples;

    for (;;) {
        Header header;
        if (!ReadExact(&header, sizeof(header))) break;

        if (header.type == kShutdown) break;

        if (header.type == kSetLanguage) {
            if (header.sampleCount < 0 || header.sampleCount > 32) {
                Emit("{\"event\":\"error\",\"id\":0,\"message\":\"Nieprawidłowy kod języka.\"}");
                continue;
            }

            std::string code(static_cast<std::size_t>(header.sampleCount), '\0');
            if (!code.empty() && !ReadExact(code.data(), code.size())) {
                EmitFatal("Przerwany strumień audio.");
                break;
            }

            language = code.empty() ? "auto" : code;
            autoDetect = code.empty() || code == "auto";
            Emit("{\"event\":\"language\",\"lang\":\"" + JsonEscape(language.c_str()) + "\"}");
            continue;
        }

        if (header.type != kTranscribe) {
            Emit("{\"event\":\"error\",\"id\":" + std::to_string(header.requestId) +
                 ",\"message\":\"Nieznany typ żądania.\"}");
            continue;
        }

        if (header.sampleCount < 0 || header.sampleCount > kSampleRate * 60) {
            Emit("{\"event\":\"error\",\"id\":" + std::to_string(header.requestId) +
                 ",\"message\":\"Nieprawidłowy rozmiar okna audio.\"}");
            continue;
        }

        pcm.resize(static_cast<std::size_t>(header.sampleCount));
        if (!pcm.empty() && !ReadExact(pcm.data(), pcm.size() * sizeof(int16_t))) {
            EmitFatal("Przerwany strumień audio.");
            break;
        }

        samples.resize(pcm.size());
        double energy = 0.0;
        for (std::size_t i = 0; i < pcm.size(); ++i) {
            const float value = static_cast<float>(pcm[i]) / 32768.0f;
            samples[i] = value;
            energy += static_cast<double>(value) * value;
        }
        const double rms = pcm.empty() ? 0.0 : std::sqrt(energy / static_cast<double>(pcm.size()));

        const auto started = std::chrono::steady_clock::now();

        if (rms < 0.0015 || pcm.size() < kSampleRate / 4) {
            const auto elapsed = std::chrono::duration_cast<std::chrono::milliseconds>(
                std::chrono::steady_clock::now() - started).count();
            Emit("{\"event\":\"result\",\"id\":" + std::to_string(header.requestId) +
                 ",\"lang\":\"\",\"elapsedMs\":" + std::to_string(elapsed) +
                 ",\"skipped\":true,\"segments\":[]}");
            continue;
        }

        whisper_full_params params = whisper_full_default_params(WHISPER_SAMPLING_GREEDY);
        params.n_threads = threads;
        params.translate = false;
        params.no_context = true;
        params.no_timestamps = false;
        params.single_segment = false;
        params.print_special = false;
        params.print_progress = false;
        params.print_realtime = false;
        params.print_timestamps = false;
        params.token_timestamps = false;
        params.suppress_blank = true;
        params.suppress_nst = true;
        params.temperature = 0.0f;
        params.temperature_inc = 0.0f;
        params.audio_ctx = 0;
        params.carry_initial_prompt = false;
        params.vad = false;

        if (autoDetect) {
            // "auto" + detect_language=false: whisper.cpp sam wykryje język
            // i od razu wykona transkrypcję (detect_language=true to tryb
            // wyłącznie wykrywania i zwraca zero segmentów).
            params.language = "auto";
            params.detect_language = false;
        } else {
            params.language = language.c_str();
            params.detect_language = false;
        }

        const int status = whisper_full(context, params, samples.data(), static_cast<int>(samples.size()));
        const auto elapsed = std::chrono::duration_cast<std::chrono::milliseconds>(
            std::chrono::steady_clock::now() - started).count();

        if (status != 0) {
            Emit("{\"event\":\"error\",\"id\":" + std::to_string(header.requestId) +
                 ",\"message\":\"whisper_full nie powiodło się (kod " + std::to_string(status) + ").\"}");
            continue;
        }

        const int languageId = whisper_full_lang_id(context);
        const char* languageCode = languageId >= 0 ? whisper_lang_str(languageId) : "";

        // Po wykryciu języka na dłuższym fragmencie stabilizujemy go dla kolejnych okien,
        // aby krótkie wypowiedzi nie przełączały języka co chwilę.
        if (autoDetect && !pcm.empty() && pcm.size() >= static_cast<std::size_t>(kSampleRate * 3) &&
            languageCode != nullptr && languageCode[0] != 0) {
            language = languageCode;
            autoDetect = false;
        }

        std::string segments = "[";
        const int count = whisper_full_n_segments(context);
        bool first = true;
        for (int i = 0; i < count; ++i) {
            const int64_t t0 = whisper_full_get_segment_t0(context, i) * 10; // 10 ms -> ms
            const int64_t t1 = whisper_full_get_segment_t1(context, i) * 10;
            const char* text = whisper_full_get_segment_text(context, i);
            if (!first) segments += ",";
            first = false;
            segments += "{\"t0\":" + std::to_string(t0) +
                        ",\"t1\":" + std::to_string(t1) +
                        ",\"text\":\"" + JsonEscape(text) + "\"}";
        }
        segments += "]";

        Emit("{\"event\":\"result\",\"id\":" + std::to_string(header.requestId) +
             ",\"lang\":\"" + JsonEscape(languageCode) + "\"" +
             ",\"elapsedMs\":" + std::to_string(elapsed) +
             ",\"skipped\":false,\"segments\":" + segments + "}");
    }

    whisper_free(context);
    return 0;
}
