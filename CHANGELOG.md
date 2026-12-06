# Lịch sử thay đổi

Dev tích hợp dùng định dạng [Keep a Changelog](https://keepachangelog.com/vi/1.1.0/).

## [Unreleased]

Version đề xuất cho người phát hành: **2.0.0** (major, đổi tên public result).

### Thay đổi

- Game nhận cùng chỉ dẫn **Apply catalog and outputs** khi key thiếu, stale hoặc null ở Submit, LoadTop, LoadAroundMe và Show; các API dùng chung cách tạo lỗi Configuration. Dev thấy đúng tên thao tác trong nhóm Undo và header code sinh.

- Người bảo trì dùng LeaderboardActions làm nguồn tên thao tác cho nút, dialog, Undo và chỉ dẫn; người kiểm chạy contract checks để bắt tên rời rạc trên source và tài liệu toàn pack.

- Dev phân biệt lỗi **Apply catalog and outputs** / **Refactor usages** / **Discard edits and pending rename** bằng khung Error; sửa draft hoặc thử lại xóa thông báo cũ. Game nhận lỗi key stale chỉ đúng nút **Apply catalog and outputs** trong Project Settings > RiseOn > Leaderboard.

- Dev đọc thông báo catalog/refactor và lỗi pending rename theo đúng tên nút **Apply catalog and outputs**, **Refactor usages** và **Discard edits and pending rename**.

- Game chạy AuthSdk.Boot trước LeaderboardSdk.Boot; gọi sớm trả Failed có lý do và chưa dựng adapter.
- Game đổi `Result<T>` thành `LeaderboardResult<T>` và `Result` thành `LeaderboardResult`.
- Game dùng `Succeeded`, `Value`, `Error` cho kết quả và `VendorDomain`/`VendorCode` cho metadata lỗi native; game có thể using cả ba namespace social mà không cần alias.
- Dev chọn tab trong dock mô phỏng chung, cuộn vùng điều khiển khi hẹp và bấm Bring controls forward để nâng dock; dev vẫn cấu hình Overlay order của pack.
- Dev chạy startup qua BootStep; API trước startup trả lỗi rõ. Game trên desktop/WebGL nhận Unsupported, Boot báo NotApplicable và không gọi SDK native.
- Dev cài Bootstrapper 3.0.0, Debug 3.0.0 và Utils 5.1.1; người phát hành chờ Debug 3.0.0 cùng đợt được served.
- Dev cài Auth 2.0.0 cùng đợt; người phát hành chờ Auth được served trước package này.
- Dev chuyển hai asset `RiseOnLeaderboardSettings.asset`, `RiseOnLeaderboardCatalog.asset` từ `Assets/Resources` sang `Assets/RiseOn/Leaderboard/Resources`; dev chuyển toàn bộ `Assets/Generated/RiseOn/Leaderboard` sang `Assets/RiseOn/Leaderboard/Generated` và giữ `.meta`. Tool chỉ tạo đường dẫn mới khi dev bấm; dev bấm **Apply catalog and outputs** một lần sau khi chuyển asset để lưu snapshot dùng cho **Discard edits and pending rename**.
- Dev dùng **Apply catalog and outputs** để ghi catalog/code; **Discard edits and pending rename** khôi phục mọi catalog draft và đảo pending refactor, giữ output đã ghi bằng **Apply catalog and outputs** và Boot settings. Dev rời trang phải chọn một trong hai phạm vi đó.
- Dev bấm **Apply catalog and outputs** để sinh code được gate ODIN_INSPECTOR; dev bỏ Odin chỉ nhận lỗi Requirements, không kéo lỗi từ Boards.g.cs.

## [1.0.0] - 2026-12-05

### Phát hành

- Dev cài Auth 1.0.0, Bootstrapper 2.0.0, Debug 2.0.0 và Utils 5.0.0 đã phát hành từ registry RiseOn.

### Sửa

- Dev cài package vào project mới import được metadata Unity; GUID và cấu hình importer giữ nguyên.
- Game không nhận page/cursor của query bị thay trong lúc kiểm Auth cuối; continuation bị bỏ được release.
- Dev dùng Revert ngay sau Refactor, trước Apply, để khôi phục caller và tên draft. Bản đảo kiểm bytes/danh sách script, tồn tại qua reload và chặn ghi đè script đã sửa tiếp.
- Người bảo trì dùng analyzer DLL được build lại từ nguồn có static local helpers; kiểm hồi quy bao gồm query race và Revert trước Apply.

### API

- Dev chỉ dùng ScoreDirection và IOSBoardType qua cấu hình Editor; hai enum nay là internal vì không thuộc API game. Checkout chưa phát hành; không đổi version package trong lượt này. Người phát hành xem đây là thu hẹp API trước baseline 1.0.0, không phải nâng cấp tương thích từ bản đã phát hành.

### Thêm

- Dev cấu hình catalog GUID ổn định, key/score structs có kiểu, fingerprint deterministic và mapping nguồn Android qua một trang settings.
- Game dùng LeaderboardSdk với Auth 1.0.0: boot phụ thuộc, guard native session, submit ACK/UnknownOutcome, Top/Around/Next, native Show và resolution Friends riêng.
- Game nhận rank/player nullable, raw score, cờ encoding/metadata, cursor khóa scope/time/occurrence và sự kiện xóa bản sao khi invalidate.
- Dev đổi key qua CodeRename, kể cả nhánh platform không active; preview stale/IO partial bị chặn hoặc báo rõ. Dev dùng board/resource mới khi đổi định nghĩa đã Apply, kể cả sau khi xóa row.
- Tester dùng fixture Library, UI Toolkit Simulation, panel Debug có xác nhận submit và analyzer ROLB001 có kiểm aliases/exemptions/pragma.

Dev dùng API mới này từ checkout local; package chưa có phiên bản leaderboard cũ để nâng cấp. Người phát hành giữ gate tài khoản/console/signing và native submit/read thật tách khỏi test mô phỏng.