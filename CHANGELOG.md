# Lịch sử thay đổi

Dev tích hợp dùng định dạng [Keep a Changelog](https://keepachangelog.com/vi/1.1.0/).

## [Unreleased]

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