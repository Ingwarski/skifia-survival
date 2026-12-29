// App-local, foreground free play only. Leave unrelated events on their normal path.
// The AppKit thread owns the monitor and held flags. Unity can poll on a
// different thread. A complete tap between two Updates still produces an edge.
#import <AppKit/AppKit.h>
#import <Carbon/Carbon.h>
#include <stdatomic.h>
#include <time.h>

static id monitor;
static bool held[2];
static _Atomic uint64_t pending[2];
static _Atomic bool requested;

// One atomic snapshot for the physics level, the Update edge and the input
// gate. Closing the gate cannot leave a key held across a pause or focus loss.
enum { WalkForward = 1, WalkBackward = 2, WalkLeft = 4, WalkRight = 8, WalkPress = 16, WalkEnabled = 32 };
static _Atomic unsigned movement;

void SkifiaMovementEnable(int active) {
    atomic_store(&movement, active && atomic_load(&requested) ? WalkEnabled : 0);
}

unsigned SkifiaMovementRead(int takePress) {
    unsigned value = takePress ? atomic_fetch_and(&movement, ~WalkPress) : atomic_load(&movement);
    return value & (takePress ? WalkPress : (WalkForward | WalkBackward | WalkLeft | WalkRight));
}

static bool direction(unsigned short code, bool down, bool repeat, NSEventModifierFlags flags) {
    unsigned bit;
    switch (code) {
        case kVK_ANSI_W: bit = WalkForward; break;
        case kVK_ANSI_S: bit = WalkBackward; break;
        case kVK_ANSI_A: bit = WalkLeft; break;
        case kVK_ANSI_D: bit = WalkRight; break;
        default: return false;
    }
    // Release owned keys even if a modifier changed in the meantime.
    if (!down) return (atomic_fetch_and(&movement, ~bit) & bit) != 0;
    if (flags & (NSEventModifierFlagCommand | NSEventModifierFlagOption)) return false;
    unsigned value = atomic_load(&movement);
    while (value & WalkEnabled) {
        if (value & bit) return true;
        if (repeat) return false;
        if (atomic_compare_exchange_weak(&movement, &value, value | bit | WalkPress)) return true;
    }
    return false;
}

static void resetKeys(void) {
    for (int i = 0; i < 2; ++i) {
        held[i] = false;
        atomic_store(&pending[i], 0);
    }
}

static bool consume(unsigned short code, bool down, bool repeat, NSEventModifierFlags flags) {
    int i = code == kVK_F1 ? 0 : code == kVK_F2 ? 1 : -1;
    if (i < 0) return direction(code, down, repeat, flags);
    if (!down) {
        bool claimed = held[i];
        held[i] = false;
        return claimed;
    }
    if (held[i]) return true;
    // Allow the Fn flag on both built-in and external keyboards.
    if (repeat || (flags & (NSEventModifierFlagCommand | NSEventModifierFlagShift |
                            NSEventModifierFlagOption | NSEventModifierFlagControl))) return false;
    held[i] = true;
    atomic_store(&pending[i], clock_gettime_nsec_np(CLOCK_UPTIME_RAW));
    return true;
}

static void updateMonitor(void) {
    resetKeys();
    if (!atomic_load(&requested)) {
        if (monitor) [NSEvent removeMonitor:monitor];
        monitor = nil;
    } else if (!monitor) {
        monitor = [NSEvent addLocalMonitorForEventsMatchingMask:NSEventMaskKeyDown | NSEventMaskKeyUp
            handler:^NSEvent *(NSEvent *event) {
                if (!atomic_load(&requested) || !NSApp.isActive || NSApp.modalWindow ||
                    !NSApp.keyWindow || (event.window && event.window != NSApp.keyWindow)) {
                    atomic_fetch_and(&movement, WalkEnabled);
                    return event;
                }
                bool down = event.type == NSEventTypeKeyDown;
                return consume(event.keyCode, down, down && event.isARepeat, event.modifierFlags) ? nil : event;
            }];
    }
}

void SkifiaDiagnosticsFocus(int active) {
    atomic_store(&requested, active != 0);
    if (!active) {
        SkifiaMovementEnable(0);
        // Discard queued taps immediately, even when removal must be queued.
        atomic_store(&pending[0], 0);
        atomic_store(&pending[1], 0);
    }
    if ([NSThread isMainThread]) updateMonitor();
    else dispatch_async(dispatch_get_main_queue(), ^{ updateMonitor(); });
}

static double take(int i) {
    uint64_t stamp = atomic_exchange(&pending[i], 0);
    return stamp ? (clock_gettime_nsec_np(CLOCK_UPTIME_RAW) - stamp) * 1e-6 : -1.0;
}

void SkifiaDiagnosticsPoll(double *f1, double *f2) {
    *f1 = take(0);
    *f2 = take(1);
}
