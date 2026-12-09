#pragma once
#include <algorithm>
#include <functional>
#include <iomanip>
#include <stdexcept>
#include <tuple>
#include <chrono>
#include <cmath>
#include <cstdint>

namespace scan {
inline bool json_progress = false;
inline size_t files_scanned = 0;
inline std::string utf8(std::wstring_view s) {
    if (s.empty()) return {};
    int n = WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, s.data(), (int)s.size(), nullptr, 0, nullptr, nullptr);
    if (!n) throw std::runtime_error("Invalid UTF-16 text");
    std::string out(n, '\0');
    WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, s.data(), (int)s.size(), out.data(), n, nullptr, nullptr);
    return out;
}
inline std::string json(std::wstring_view s) {
    std::ostringstream out; out << '"';
    for (unsigned char c : utf8(s)) {
        if (c == '"' || c == '\\') out << '\\' << c;
        else if (c < 32) out << "\\u" << std::hex << std::setw(4) << std::setfill('0') << (unsigned)c << std::dec;
        else out << c;
    }
    out << '"'; return out.str();
}
inline std::wstring extension(std::filesystem::path const& p) {
    auto s = p.extension().wstring();
    std::transform(s.begin(), s.end(), s.begin(), towlower); return s;
}
using Clock = std::chrono::steady_clock;
inline auto task_started = Clock::now();
inline auto scan_started = task_started;
inline Clock::time_point last_emit{};
inline size_t files_total=0, files_completed=0;
inline uintmax_t bytes_total=0, bytes_completed=0, current_weight=0;
inline double current_fraction=0;
inline std::wstring current_asset;
inline double elapsed_seconds() { return std::chrono::duration<double>(Clock::now()-task_started).count(); }
inline void emit_progress(std::string const& stage, bool force=false) {
    auto now=Clock::now();
    if (!force && std::chrono::duration<double>(now-last_emit).count()<0.2) return;
    last_emit=now;
    double completed=static_cast<double>(bytes_completed)+current_weight*current_fraction;
    double percent=bytes_total?std::clamp(100.0*completed/bytes_total,0.0,100.0):0.0;
    double scan_elapsed=std::chrono::duration<double>(now-scan_started).count();
    std::optional<double> remaining;
    if(stage=="scanning" && scan_elapsed>=0.25 && completed>0 && bytes_total>0)
        remaining=std::max(0.0,(bytes_total-completed)*scan_elapsed/completed);
    if(json_progress) {
        std::cout << "{\"type\":\"progress\",\"stage\":\"" << stage << "\",\"files_scanned\":" << files_scanned
          << ",\"files_completed\":" << files_completed << ",\"files_total\":" << files_total
          << ",\"bytes_completed\":" << static_cast<uintmax_t>(completed) << ",\"bytes_total\":" << bytes_total
          << ",\"scan_percent\":" << percent << ",\"elapsed_seconds\":" << elapsed_seconds() << ",\"eta_seconds\":";
        if(remaining && std::isfinite(*remaining))std::cout<<*remaining;else std::cout<<"null";
        std::cout << ",\"asset\":" << json(current_asset) << "}" << std::endl;
    } else if(remaining) {
        std::cout << "Progress " << files_completed << '/' << files_total << " | elapsed " << elapsed_seconds() << "s | estimated remaining " << *remaining << "s" << std::endl;
    }
}
inline void prepare_progress(size_t count,uintmax_t bytes) {
    files_total=count;bytes_total=bytes;scan_started=Clock::now();emit_progress("scanning",true);
}
inline void progress(std::wstring const& asset) {
    ++files_scanned; current_asset=asset;
    if(!json_progress)std::cout<<utf8(asset)<<std::endl;
    emit_progress("scanning",files_scanned==1);
}
inline void advance(size_t index,size_t size) {
    if(size)current_fraction=std::max(current_fraction,static_cast<double>(index)/size);
    emit_progress("scanning");
}
inline void finish_file() {
    bytes_completed+=current_weight;current_weight=0;current_fraction=0;++files_completed;
    emit_progress("scanning",files_completed==files_total);
}
inline void atomic_write(std::filesystem::path const& target, std::function<void(std::filesystem::path const&)> const& writer) {
    auto full = std::filesystem::absolute(target);
    std::filesystem::create_directories(full.parent_path());
    auto temp = full; temp += L".tmp." + std::to_wstring(GetCurrentProcessId()) + L"." + std::to_wstring(GetTickCount64());
    if (std::filesystem::exists(temp)) throw std::runtime_error("Temporary output already exists");
    try {
        writer(temp);
        if (!MoveFileExW(temp.c_str(), full.c_str(), MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH))
            throw std::system_error((int)GetLastError(), std::system_category(), "Commit output");
    } catch (...) { std::error_code ec; std::filesystem::remove(temp, ec); throw; }
}
}
