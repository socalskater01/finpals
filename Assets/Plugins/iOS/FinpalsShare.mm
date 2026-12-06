// FINPALS photo mode: share a saved PNG with the iOS share sheet (Save Image, Messages, AirDrop...).
// Called from PhotoShare.cs. "Save Image" needs NSPhotoLibraryAddUsageDescription in Info.plist,
// which Assets/Editor/PhotoSharePostBuild.cs adds to the Xcode project.
#import <UIKit/UIKit.h>

extern UIViewController* UnityGetGLViewController();

extern "C" void _FinpalsShareImage(const char* path)
{
    if (path == NULL) return;
    NSString* p = [NSString stringWithUTF8String:path];
    UIImage* image = [UIImage imageWithContentsOfFile:p];
    if (image == nil) return;

    UIActivityViewController* share = [[UIActivityViewController alloc] initWithActivityItems:@[image] applicationActivities:nil];
    UIViewController* root = UnityGetGLViewController();
    if (root == nil) return;

    // iPad shows the sheet as a popover, which must be anchored somewhere
    if (share.popoverPresentationController != nil)
    {
        CGRect b = root.view.bounds;
        share.popoverPresentationController.sourceView = root.view;
        share.popoverPresentationController.sourceRect = CGRectMake(CGRectGetMidX(b), CGRectGetMidY(b), 1, 1);
        share.popoverPresentationController.permittedArrowDirections = 0;
    }
    [root presentViewController:share animated:YES completion:nil];
}
