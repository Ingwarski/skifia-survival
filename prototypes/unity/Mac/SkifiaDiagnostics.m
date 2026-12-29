// App-local, foreground B3 only. Leave every other event on its normal path.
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

static void resetKeys(void) {
    for (int i = 0; i < 2; ++i) {
        held[i] = false;
        atomic_store(&pending[i], 0);
    }
}

static bool consume(unsigned short code, bool down, bool repeat, NSEventModifierFlags flags) {
    int i = code == kVK_F1 ? 0 : code == kVK_F2 ? 1 : -1;
    if (i < 0) return false;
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
                    !NSApp.keyWindow || (event.window && event.window != NSApp.keyWindow)) return event;
                bool down = event.type == NSEventTypeKeyDown;
                return consume(event.keyCode, down, down && event.isARepeat, event.modifierFlags) ? nil : event;
            }];
    }
}

void SkifiaDiagnosticsFocus(int active) {
    atomic_store(&requested, active != 0);
    if (!active) {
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
