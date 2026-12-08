# Hướng dẫn cho người bảo trì

Người bảo trì đọc README và Tests/README trước khi đổi API. Người bảo trì giữ ranh giới Leaderboard → Auth; pack không authenticate, phát thưởng, ghi Data hoặc tải friend list.

Người bảo trì giữ C# BOM + CRLF, không newline cuối; code/comment dùng American English. Người bảo trì gate mọi asmdef bằng ODIN_INSPECTOR, trừ Requirements độc lập Editor-only, không engine/reference và autoReferenced=false.

Người bảo trì đọc [BootStep](Runtime/Boot/LeaderboardBootStep.cs) và [settings](Runtime/Settings/LeaderboardSettings.cs) khi đổi boot. Leaderboard khai stage Prepare và Requires(AuthSdk.Boot); LocalOnly chỉ chuẩn bị provider, không cho dispatch dịch vụ. Người bảo trì không init từ getter hoặc thêm auth listener.

Người bảo trì giữ checked integer encoding, definition/resource ownership sau **Apply catalog and outputs**, native rank nullable và cursor account/query/time/occurrence. Người bảo trì dùng Utils CodeRename và supplement Roslyn; không thêm alias hoặc text replacement cho game.

Người bảo trì giữ vendor baseline và provenance. Android Task callbacks không gắn lifecycle Activity để UI/pause không làm mất completion/cleanup. Game Center class bridge và framework link thuộc pack; vendor SDK giữ nguyên source/GUID/license. Người bảo trì không đọc credential, keychain hoặc sửa console từ công cụ này.

Người kiểm chạy batchmode trên project dùng một lần; native build helper thay cấu hình probe, không chạy trên game. Người kiểm tách compile/link, runtime LocalOnly và SignedIn service evidence. Ảnh settings chạy trên desktop ẩn, không mở cửa sổ trên desktop người dùng.

Người bảo trì chạy tooling được pin trong riseon-tooling.json, analyzer checks, EditMode/PlayMode, Player scripts Android/iOS và negative Odin gate. Người bảo trì giữ báo cáo/log ngoài repo và ghi thay đổi vào CHANGELOG [Unreleased]. Người phát hành cần quyền riêng cho push/tag/registry và phải có console/account/signing phù hợp để nghiệm thu native service.
Người bảo trì đối chiếu [chuẩn tooling được pin](https://github.com/riseongamestudio/upm/blob/ef3d591f077bd551245b05a5280f68e181bde0c5/CONTRIBUTING.md) khi cập nhật launcher hoặc workflow.


Người kiểm chạy contract checks bằng .NET SDK 9.0.321 từ repo Auth: `dotnet run --project Tests~/ActionContracts/ActionContractChecks.csproj -c Release -- <Auth> <Friends> <Leaderboard>`. Roslyn kiểm nguồn tên thao tác trên toàn source C# và tài liệu; mutation checks đưa lỗi vào file mới để kiểm bộ chặn. Người bảo trì sửa tên trong LeaderboardActions và cập nhật tài liệu cùng lượt.
