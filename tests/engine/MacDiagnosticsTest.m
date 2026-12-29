// No windows or input injection. Exercise the actual bundle's routing code.
#import "../../prototypes/unity/Mac/SkifiaDiagnostics.m"
#include <assert.h>

int main(void) {
    [NSApplication sharedApplication];
    SkifiaDiagnosticsFocus(1);
    assert(monitor != nil);
    id installed = monitor;
    SkifiaDiagnosticsFocus(1);
    assert(monitor == installed);
    double f1, f2;
    assert(!consume(kVK_Escape, true, false, 0));
    assert(!consume(kVK_F3, true, false, 0));
    for (NSNumber *flag in @[@(NSEventModifierFlagCommand), @(NSEventModifierFlagOption),
                             @(NSEventModifierFlagControl), @(NSEventModifierFlagShift)]) {
        assert(!consume(kVK_F1, true, false, flag.unsignedIntegerValue));
        assert(!consume(kVK_F1, false, false, 0));
    }
    SkifiaDiagnosticsPoll(&f1, &f2);
    assert(f1 < 0 && f2 < 0);
    assert(consume(kVK_F1, true, false, NSEventModifierFlagFunction));
    assert(consume(kVK_F2, true, false, 0));
    assert(consume(kVK_F2, false, false, 0));
    SkifiaDiagnosticsPoll(&f1, &f2);
    assert(f1 >= 0 && f2 >= 0);
    assert(consume(kVK_F1, true, true, 0));
    assert(consume(kVK_F1, true, false, 0));
    assert(consume(kVK_F1, false, false, NSEventModifierFlagShift));
    SkifiaDiagnosticsPoll(&f1, &f2);
    assert(f1 < 0 && f2 < 0);
    assert(consume(kVK_F1, true, false, 0));

    assert(!consume(kVK_ANSI_W, true, false, 0));
    SkifiaMovementEnable(1);
    assert(!consume(kVK_ANSI_E, true, false, 0));
    assert(!consume(kVK_ANSI_W, true, false, NSEventModifierFlagCommand));
    assert(!consume(kVK_ANSI_D, true, false, NSEventModifierFlagOption));
    assert(!SkifiaMovementRead(0) && !SkifiaMovementRead(1));
    assert(consume(kVK_ANSI_W, true, false, NSEventModifierFlagShift | NSEventModifierFlagControl));
    assert(SkifiaMovementRead(0) == 1 && SkifiaMovementRead(0) == 1);
    assert(SkifiaMovementRead(1) && !SkifiaMovementRead(1));
    assert(consume(kVK_ANSI_W, true, true, 0));
    assert(consume(kVK_ANSI_W, true, false, 0));
    assert(!SkifiaMovementRead(1) && SkifiaMovementRead(0) == 1);
    assert(consume(kVK_ANSI_D, true, false, 0) && SkifiaMovementRead(0) == 9);
    assert(consume(kVK_ANSI_S, true, false, 0) && SkifiaMovementRead(0) == 11);
    assert(consume(kVK_ANSI_A, true, false, 0) && SkifiaMovementRead(0) == 15);
    assert(consume(kVK_ANSI_W, false, false, NSEventModifierFlagCommand));
    assert(SkifiaMovementRead(0) == 14);
    SkifiaMovementEnable(0);
    assert(!SkifiaMovementRead(0) && !SkifiaMovementRead(1));
    SkifiaMovementEnable(1);
    assert(!consume(kVK_ANSI_D, true, true, 0));
    assert(consume(kVK_ANSI_A, true, false, 0));
    assert(consume(kVK_ANSI_A, false, false, 0));
    assert(!SkifiaMovementRead(0) && SkifiaMovementRead(1) && !SkifiaMovementRead(1));
    assert(consume(kVK_ANSI_W, true, false, 0));
    SkifiaDiagnosticsFocus(0);
    assert(monitor == nil);
    assert(!SkifiaMovementRead(0) && !SkifiaMovementRead(1));
    SkifiaDiagnosticsFocus(1);
    assert(!consume(kVK_ANSI_W, true, false, 0));
    SkifiaMovementEnable(1);
    assert(!consume(kVK_ANSI_W, true, true, 0));
    assert(!SkifiaMovementRead(0) && !SkifiaMovementRead(1));
    SkifiaDiagnosticsFocus(0);
    assert(!consume(kVK_F1, true, true, 0));
    SkifiaDiagnosticsPoll(&f1, &f2);
    assert(f1 < 0 && f2 < 0);
    return 0;
}
