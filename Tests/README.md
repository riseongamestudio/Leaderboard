# Hướng dẫn cho người kiểm

Người kiểm tạo project thử ngoài repo, cài Odin và define ODIN_INSPECTOR, thêm package này vào manifest.testables. Người kiểm dùng Auth 2.0.0 và cùng baseline dependencies trong package.json; native Apple chỉ cài trên project Mac/iOS. Người kiểm chạy Unity batchmode với timeout, không mở Editor GUI trên desktop người dùng.

Người kiểm chạy `-runTests -testPlatform EditMode -testFilter RiseOn.Leaderboard.Tests` để kiểm packing, metadata, session/cursor, recurring, TTL, lỗi row và catalog. Query race kiểm tab mới dispatch trong lúc query cũ đang kiểm Auth cuối, release continuation và không cache kết quả bị bỏ. Fixture EditMode chỉ inject session mô phỏng qua reflection ở test; runtime pack không dùng reflection.

Người kiểm tạo cấu hình và sinh debug menu tại Project Settings > RiseOn > Debug trong project thử trước khi chạy `-runTests -testPlatform PlayMode -testFilter RiseOn.Leaderboard.Tests`. Bootstrapper vẫn kiểm stage/dependency thật; test không bỏ gate cấu hình. PlayMode kiểm UIDocument, native-UI busy/close, pending callbacks, Friends và UnknownOutcome khi hủy submit sau dispatch.

Người kiểm dùng các executeMethod `RiseOn.Leaderboard.Tests.LeaderboardArtifactEvidence.Create`, `Verify`, `Reverse` trong ba lượt Unity riêng trên project dùng một lần. Các probe này ghi Assets/RiseOn/Leaderboard/Resources, Assets/RiseOn/Leaderboard/Generated và Assets/LeaderboardArtifactProbe; không dùng trên game thật. Verify kiểm deterministic bytes, constant source, aliases/conditional branches và stale preview. Verify chạy **Apply catalog and outputs** ban đầu → **Preview renames** → **Refactor usages** → **Discard edits and pending rename**, không **Apply catalog and outputs** giữa **Refactor usages** / **Discard edits and pending rename**; probe còn kiểm caller sửa tiếp bị chặn và draft được khôi phục. Reverse kiểm rename ngược sau khi đã **Apply catalog and outputs**.

Người kiểm chạy `dotnet run --project Generator~/Tests/AnalyzerChecks.csproj -c Release` để kiểm ROLB001. Người kiểm dùng LeaderboardEvidence.Compile cho Player scripts Android/iOS và project không Odin cho negative gate; missing-Odin chỉ được có diagnostic Requirements.

Người kiểm dùng LeaderboardEvidence.BuildAndroid/BuildIOS chỉ trong project thử có LeaderboardNativeProbe. Các helper build thay vendor/app/scene settings của project thử; AppId 1 là probe, không xác nhận console thật. Người kiểm SignedIn cần game/signing/tester đúng và account test được người có quyền chuẩn bị; helper không đăng nhập tài khoản.

Người kiểm cần ảnh settings chạy LeaderboardCapture.Run trên desktop Win32 riêng bằng HiddenDesk, gộp mọi case vào một run. Capture dùng GUIView render readback; cửa sổ không nằm trên desktop người dùng. Người kiểm không dùng screenshot để thay native service evidence.

Người kiểm đọc [README](../README.md) để đối chiếu API.
