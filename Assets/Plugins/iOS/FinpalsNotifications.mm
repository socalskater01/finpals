// FINPALS local notifications (merchant visits). A tiny native bridge instead of the Mobile
// Notifications package, so Packages/manifest.json (part of the frozen brain release lock) stays untouched.
// Called from MerchantNotifications.cs via [DllImport("__Internal")].
#import <Foundation/Foundation.h>
#import <UserNotifications/UserNotifications.h>

static NSString* FPString(const char* s) { return s ? [NSString stringWithUTF8String:s] : @""; }

extern "C" {

void _FinpalsNotifAsk()
{
    [[UNUserNotificationCenter currentNotificationCenter]
        requestAuthorizationWithOptions:(UNAuthorizationOptionAlert | UNAuthorizationOptionSound)
        completionHandler:^(BOOL granted, NSError* error) {}];
}

void _FinpalsNotifSchedule(const char* ident, const char* title, const char* body, double seconds)
{
    if (seconds < 1.0) return;
    UNMutableNotificationContent* c = [[UNMutableNotificationContent alloc] init];
    c.title = FPString(title);
    c.body = FPString(body);
    c.sound = [UNNotificationSound defaultSound];
    c.threadIdentifier = @"merchants";
    UNTimeIntervalNotificationTrigger* t = [UNTimeIntervalNotificationTrigger triggerWithTimeInterval:seconds repeats:NO];
    UNNotificationRequest* r = [UNNotificationRequest requestWithIdentifier:FPString(ident) content:c trigger:t];
    [[UNUserNotificationCenter currentNotificationCenter] addNotificationRequest:r withCompletionHandler:nil];
}

void _FinpalsNotifClear(const char* ident)
{
    NSArray* ids = @[FPString(ident)];
    UNUserNotificationCenter* nc = [UNUserNotificationCenter currentNotificationCenter];
    [nc removePendingNotificationRequestsWithIdentifiers:ids];
    [nc removeDeliveredNotificationsWithIdentifiers:ids];
}

}
