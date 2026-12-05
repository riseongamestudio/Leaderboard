# Adapter native

Dev Android giữ Play Games 2.3.0 / Games v2 22.1.0. Bridge gọi LeaderboardsClient trực tiếp: submitScoreImmediate, Top/PlayerCentered/loadMore, native intent với collection/time span, và resolution Friends trên Activity riêng. Auth vẫn là bên duy nhất authenticate. Callback JNI được preserve; consumer rules giữ bridge và Activity. Bridge không dùng ACK boolean của wrapper ReportScore như bằng chứng server đã nhận.

Dev hiểu rằng public PGS loadMore nhận LeaderboardScoreBuffer. Adapter sở hữu buffer còn cần cho continuation, giải phóng khi consume, query mới, invalidate, hủy kết quả hoặc shutdown. Cursor của game chỉ mang continuation opaque managed. Wrapper Game Center được giữ hết await rồi dispose; ảnh được sao chép sang managed bytes trước khi trả player.

Dev iOS dùng vendor source Apple 27.0 (GameKit 4.1.0, Core 3.3.0) có native libraries đã build. LeaderboardSubmit.mm bind public class method `GKLeaderboard submitScore:context:player:leaderboardIDs:completionHandler:` cho classic/current recurring; postprocessor liên kết GameKit.framework vào UnityFramework. Adapter không dùng Unity Social hoặc thêm native auth listener.

Người kiểm phân biệt compile/link, runtime LocalOnly trên máy ảo và submit/read SignedIn. Compile hoặc app mở được không xác nhận ID console, Best Score, tester/signing, classic submit hay recurring occurrence thật. Người phát hành cần native evidence với account test của đúng game trước khi chứng nhận các nhánh đó.

Nguồn SDK cho người bảo trì: [LeaderboardsClient](https://developers.google.com/android/reference/com/google/android/gms/games/LeaderboardsClient), [Unity PGS pagination](https://developer.android.com/games/pgs/unity/leaderboards), [Apple wrapper 27.0](https://github.com/apple/unityplugins/blob/27.0/plug-ins/Apple.GameKit/Apple.GameKit_Unity/Assets/Apple.GameKit/Source/Leaderboards/GKLeaderboard.cs).

Dev quay lại [README](../../README.md) để xem ranh giới API.