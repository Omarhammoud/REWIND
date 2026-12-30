#import <UIKit/UIKit.h>

// Generators are kept and re-prepared, which avoids the delay of waking the Taptic Engine each time.
extern "C" void RewindHaptic(int kind)
{
    static UIImpactFeedbackGenerator *light, *medium, *heavy;
    static UISelectionFeedbackGenerator *tick;
    if (light == nil)
    {
        light = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
        medium = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleMedium];
        heavy = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleHeavy];
        tick = [[UISelectionFeedbackGenerator alloc] init];
    }
    switch (kind)
    {
        case 0: [light impactOccurred]; [light prepare]; break;
        case 1: [medium impactOccurred]; [medium prepare]; break;
        case 2: [heavy impactOccurred]; [heavy prepare]; break;
        default: [tick selectionChanged]; [tick prepare]; break;
    }
}
