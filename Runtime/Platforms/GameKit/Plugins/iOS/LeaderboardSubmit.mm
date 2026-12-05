#import <GameKit/GameKit.h>
#import <Foundation/Foundation.h>

// GameKit class submission, compiled against Apple's public API. No authentication listener is installed here.
extern "C" void RiseOnLeaderboard_Submit(int64_t request, const char* board, int64_t score, int64_t context,
    void (*completed)(int64_t, const char*, int64_t, const char*)) {
    NSString* identifier = [NSString stringWithUTF8String:board];
    dispatch_async(dispatch_get_main_queue(), ^{
        [GKLeaderboard submitScore:score context:(NSUInteger)context player:GKLocalPlayer.localPlayer
            leaderboardIDs:@[identifier] completionHandler:^(NSError* error) {
                completed(request, error ? error.domain.UTF8String : nullptr, error ? error.code : 0,
                    error ? error.localizedDescription.UTF8String : nullptr);
            }];
    });
}
