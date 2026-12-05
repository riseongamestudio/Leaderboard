# Quy trình cho dev

Dev dùng Project Settings > RiseOn > Leaderboard. Issues nằm đầu trang; Boards/Boot/Simulation dùng controls Utils, Undo và DeferredSave. Dev thêm board với ID thật từ console, một hoặc hai field Int64 và đơn vị nguyên; một field sinh key long, hai field sinh score struct. Dev không sửa định nghĩa đã Apply tại chỗ.

Dev dùng ID Android local khi chưa có nguồn vendor. Dev có nguồn constants thì link MonoScript và public const string, có thể viết `Namespace.Type.Member`. Link thay thế ID local; unlink để ID trống. Apply resolve constant đã compile theo GUID/path, không giữ bản sao ID editable cạnh nguồn. Dev dùng Export Android constants nếu cần artifact vendor từ mapping local; nút ghi file ở Assets/Generated/RiseOn/Leaderboard và không publish console.

Dev bấm Apply để tạo `Assets/Generated/RiseOn/Leaderboard/Boards.g.cs`, `Catalog.leaderboard` và `Assets/Resources/RiseOnLeaderboardCatalog.asset`. Dev chờ compile trước khi dùng key. Input và code không có timestamp; reorder không đổi bytes. Dev sửa external source rồi Apply khi issue stale xuất hiện; build không tự sửa output.

Dev đổi key qua Preview renames → xem danh sách paths → Refactor usages → Apply. Refactor dùng Utils CodeRename và supplement Roslyn cho conditional/platform assemblies; strings/comments thường được giữ nguyên. Preview lưu bytes và membership của scripts; script/draft đổi thì preview lại. I/O failure thử khôi phục bytes và báo các path chưa khôi phục được.

Dev dùng Revert trước Refactor để bỏ tên draft. Sau Refactor nhưng trước Apply, Revert khôi phục đúng bytes caller và trả tên catalog, kể cả khi dev đã sửa tiếp tên draft. Bản đảo lưu trong Library qua reload; dev giữ nguyên bytes và danh sách script để dùng Revert. Nếu script đã đổi, Revert báo stale và giữ nguyên caller/draft; dev khôi phục script hoặc Apply tên refactored rồi thực hiện rename ngược có preview mới. Dev Apply hoặc Revert refactor đang chờ trước khi preview lượt khác. Sau Apply, dev muốn quay lại tên trước thực hiện một rename có preview mới. Dev xóa row chỉ khi preview không còn usages; thao tác không xóa điểm/console và không giải phóng ownership resource đã Apply.

Tester dùng Auth simulation để chọn platform/account. Leaderboard fixture chỉ chọn dữ liệu/kết quả trong Library/RiseOn/LeaderboardSimulation; không có auth flag thứ hai. Tester dùng Complete pending operations, Revoke Friends access hoặc Expire Friends cache để kiểm callback/invalidations. Tester không dùng mô phỏng như native evidence.

Dev quay lại [README](../README.md) để tích hợp game.