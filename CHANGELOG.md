# Lịch sử thay đổi

Dev tích hợp dùng định dạng [Keep a Changelog](https://keepachangelog.com/vi/1.1.0/).

## [Unreleased]

## [3.0.1] - 2026-12-09

- Dev dùng Auth 3.0.1 để dock giả lập chung phủ theme mọi control con; CI kiểm contract tên thao tác trên từng commit và tag.

## [3.0.0] - 2026-12-08


### Thay đổi

- Dev cấu hình lịch boot theo profile của Bootstrapper 4.0.0; pack khai mặc định qua `CreateDefaults()` và giữ cấu hình nghiệp vụ riêng.
- Consumer nhận lỗi rõ khi chờ trước kích hoạt hoặc khi profile tắt step; dependency RiseOn khớp các version đã kiểm trong sandbox local.

## [2.0.2] - 2026-12-08

### Sửa

- Người bảo trì dùng Utils 6.0.0 cho helper test và điều phối rename dùng chung; không còn bản sao FileGuard hoặc compiler runner trong pack.


## [2.0.1] - 2026-12-07

### Thay đổi

- Dev Preview/Refactor/Undo rename dùng một lượt phân tích symbol cho Editor, Player và nhánh điều kiện; runner bỏ assembly không có source ứng viên trước khi tạo metadata, giữ inverse/rollback và kiểm snapshot trước khi ghi.

- Dev tích hợp cài `com.riseon.utils` tối thiểu 5.1.3 để rename trong settings (Preview/Refactor/Undo qua CodeRename) chạy tiến trình phân tích bằng GC workstation, không vượt giới hạn 60 giây ở lần chạy đầu.

- Dev tích hợp dùng các bản cùng đợt: `com.riseon.auth` 2.0.1.

- Dev tích hợp cài `com.riseon.bootstrapper` 3.0.1 theo bảng dependency trong README.

## [2.0.0] - 2026-12-06

Người nâng từ 1.0.0 đổi tên public result theo hướng dẫn bên dưới (major 2.0.0).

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
- Dev cài Bootstrapper 3.0.0, Debug 3.0.0 và Utils 5.1.1.
- Dev cài Auth 2.0.0 từ registry RiseOn.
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