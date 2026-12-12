// HeadPilot's native adapter for PodMotion v0.3.3. No input or driver operations here.
#include "podmotion/tracker.hpp"
#include <mutex>
#include <cwctype>
#include <thread>
#include <algorithm>

namespace {
struct Live {
    double yaw{}, pitch{}, roll{}, rate{};
    unsigned long long sequence{}, sampleTime{};
    int status{}, error{}, left{-1}, right{-1}, box{-1}, service{}, outputError{};
    wchar_t device[128]{};
};
static_assert(offsetof(Live, device) == 76);
std::mutex mutex;
Live live;
tracker::Controls controls;

void state(int status, int error = 0) {
    std::lock_guard lock(mutex);
    live.status = status;
    live.error = error;
    if (status != 3) live.rate = 0;
}
bool matches(std::wstring name, std::wstring alias) {
    auto lower = [](std::wstring& text) {
        for (auto& ch : text) ch = static_cast<wchar_t>(std::towlower(ch));
    };
    lower(name);
    lower(alias);
    if (!alias.empty()) return name == alias;
    return name.find(L"airpod") != name.npos || name.find(L"beats") != name.npos;
}
void stream(HANDLE stop, const std::filesystem::path& cal, const std::wstring& alias) {
    head_pose::Axes axes = head_pose::calibrate({-0.425, 0.898, 0.117}, {0.275, 0.115, -0.954});
    try { if (std::filesystem::is_regular_file(cal)) axes = tracker::load_axes(cal); }
    catch (const std::exception&) {} // Same fallback as the original desktop client.
    bool reopen = true;
    while (WaitForSingleObject(stop, 0) == WAIT_TIMEOUT) {
        try {
            const auto devices = tracker::devices();
            auto pick = devices.end();
            for (auto it = devices.begin(); it != devices.end(); ++it) {
                if (matches(it->name, alias) && (pick == devices.end() || it->connected)) pick = it;
                if (pick != devices.end() && pick->connected) break;
            }
            const auto connected = pick != devices.end() && pick->connected;
            {
                std::lock_guard lock(mutex);
                const auto seq = live.sequence;
                live = {};
                live.sequence = seq;
                live.status = connected ? 1 : 0;
                if (pick != devices.end()) {
                    const auto count = std::min<std::size_t>(pick->name.size(), 127);
                    std::copy_n(pick->name.data(), count, live.device);
                }
            }
            if (!connected) {
                if (WaitForSingleObject(stop, 1800) != WAIT_TIMEOUT) break;
                continue;
            }
            controls.recenter = false;
            tracker::bridge(pick->address, axes, 0, stop, [&](const tracker::Update& u) {
                std::lock_guard lock(mutex);
                live.status = u.state == tracker::State::tracking ? 3 : u.state == tracker::State::waiting ? 4 : 2;
                live.rate = u.rate;
                live.service = u.service;
                live.outputError = u.udp_error;
                auto pct = [](auto level) { return level ? static_cast<int>(*level) : -1; };
                live.left = pct(u.battery.left);
                live.right = pct(u.battery.right);
                live.box = pct(u.battery.charging_case);
            }, &controls, {}, [&](const auto& pose) {
                std::lock_guard lock(mutex);
                live.yaw = pose[3]; live.pitch = pose[4]; live.roll = pose[5];
                live.sampleTime = GetTickCount64();
                ++live.sequence;
                live.status = 3;
                reopen = true;
            }, 16, reopen);
        } catch (const tracker::Cancelled&) {
            break;
        } catch (const tracker::PoseUnavailable&) {
            reopen = false;
            state(4);
        } catch (const std::system_error& e) {
            state(5, e.code().value());
        } catch (const std::exception&) {
            state(5, -1);
        }
        if (WaitForSingleObject(stop, 1800) != WAIT_TIMEOUT) break;
    }
}
}
#define API extern "C" __declspec(dllexport)
API void hpRead(Live* value) {
    std::lock_guard lock(mutex);
    *value = live;
}
API void hpOptions(int rate, int output, int drift) {
    controls.sample_interval_us = rate == 100 ? 10000 : rate == 60 ? 16667 : 20000;
    controls.invert_roll = false; // Positive roll about the forward axis is right-ear-down.
    controls.compensate_yaw_drift = drift != 0;
    controls.apply_udp(telemetry::udp_config_from_profile(output > 0 ? output - 1 : 0, 4242, 4243));
    controls.enable_output = output != 0;
}
API void hpRun(HANDLE stop, const wchar_t* calibration, const wchar_t* alias) {
    try { stream(stop, calibration, alias); }
    catch (...) { state(5, -1); return; }
    state(0);
}
