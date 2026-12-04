#import <UIKit/UIKit.h>
#import "UnityInterface.h"

typedef void (*RiseOnBootPicked)(long long, int);
static UIAlertController *riseOnBootAlert;
static long long riseOnBootOwner;

extern "C" void RiseOnBootShow(long long identifier, const char *title, const char *message, const char *first, const char *second, const char *third, int count, RiseOnBootPicked callback) {
    NSString *heading = title ? [NSString stringWithUTF8String:title] : @"";
    NSString *body = message ? [NSString stringWithUTF8String:message] : @"";
    NSMutableArray<NSString *> *labels = [NSMutableArray array];
    const char *values[] = {first, second, third};
    for (int index = 0; index < count && index < 3; ++index) [labels addObject:values[index] ? [NSString stringWithUTF8String:values[index]] : @""];
    dispatch_async(dispatch_get_main_queue(), ^{
        UIViewController *presenter = UnityGetGLViewController();
        if (riseOnBootAlert || count < 1 || count > 3 || UIApplication.sharedApplication.applicationState != UIApplicationStateActive || presenter.presentedViewController) { callback(identifier, -1); return; }
        riseOnBootOwner = identifier;
        riseOnBootAlert = [UIAlertController alertControllerWithTitle:heading message:body preferredStyle:UIAlertControllerStyleAlert];
        for (int index = 0; index < count; ++index) {
            [riseOnBootAlert addAction:[UIAlertAction actionWithTitle:labels[index] style:UIAlertActionStyleDefault handler:^(UIAlertAction *action) {
                if (riseOnBootOwner != identifier) return;
                [presenter dismissViewControllerAnimated:YES completion:^{
                    if (riseOnBootOwner != identifier) return;
                    riseOnBootAlert = nil; riseOnBootOwner = 0; callback(identifier, index);
                }];
            }]];
        }
        [presenter presentViewController:riseOnBootAlert animated:YES completion:nil];
    });
}
extern "C" void RiseOnBootDismiss(long long identifier) {
    dispatch_async(dispatch_get_main_queue(), ^{
        if (riseOnBootOwner != identifier) return;
        [riseOnBootAlert dismissViewControllerAnimated:YES completion:nil]; riseOnBootAlert = nil; riseOnBootOwner = 0;
    });
}
