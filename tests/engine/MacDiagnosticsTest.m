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
    SkifiaDiagnosticsFocus(0);
    assert(monitor == nil);
    assert(!consume(kVK_F1, true, true, 0));
    SkifiaDiagnosticsPoll(&f1, &f2);
    assert(f1 < 0 && f2 < 0);
    return 0;
}
