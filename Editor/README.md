# Quy trình cho dev

Dev dùng Project Settings > RiseOn > Leaderboard. Issues nằm đầu trang; Boards/Boot/Simulation dùng controls Utils, Undo và DeferredSave. Dev thêm board với ID thật từ console, một hoặc hai field Int64 và đơn vị nguyên; một field sinh key long, hai field sinh score struct. Dev không sửa định nghĩa đã ghi bằng **Apply catalog and outputs** tại chỗ.

Dev dùng ID Android local khi chưa có nguồn vendor. Dev có nguồn constants thì link MonoScript và public const string, có thể viết `Namespace.Type.Member`. Link thay thế ID local; unlink để ID trống. Dev bấm **Apply catalog and outputs** để resolve constant đã compile theo GUID/path, không giữ bản sao ID editable cạnh nguồn. Dev dùng Export Android constants nếu cần artifact vendor từ mapping local; nút ghi file ở Assets/RiseOn/Leaderboard/Generated và không publish console.

Dev bấm **Apply catalog and outputs** để tạo `Assets/RiseOn/Leaderboard/Generated/Boards.g.cs`, `Catalog.leaderboard` và `Assets/RiseOn/Leaderboard/Resources/RiseOnLeaderboardCatalog.asset`. Dev chờ compile trước khi dùng key. Input và code không có timestamp; reorder không đổi bytes. Dev sửa external source rồi bấm **Apply catalog and outputs** khi issue stale xuất hiện; build không tự sửa output.

Dev đổi key qua Preview renames → xem danh sách paths → Refactor usages → Apply catalog and outputs. **Refactor usages** dùng Utils CodeRename và supplement Roslyn cho conditional/platform assemblies; strings/comments thường được giữ nguyên. **Preview renames** lưu bytes và membership của scripts; script/draft đổi thì preview lại. I/O failure thử khôi phục bytes và báo các path chưa khôi phục được.

Dev dùng **Apply catalog and outputs** để ghi runtime catalog và code. Dev dùng **Discard edits and pending rename** để bỏ mọi catalog draft và đảo riêng refactor chưa ghi bằng **Apply catalog and outputs**; Boot settings và output đã ghi bằng **Apply catalog and outputs** giữ nguyên. Dev rời trang còn draft phải chọn **Apply catalog and outputs** hoặc **Discard edits and pending rename**. Dev giữ nguyên bytes/danh sách script để đảo refactor; nếu stale, dev sửa lại script hoặc bấm **Apply catalog and outputs** với tên đã refactor trước khi làm lượt rename ngược có preview mới. Dev hiểu Undo asset không đồng nghĩa đảo source và generated output.

Tester dùng Auth simulation để chọn platform/account. Leaderboard fixture chỉ chọn dữ liệu/kết quả trong Library/RiseOn/LeaderboardSimulation; không có auth flag thứ hai. Tester dùng Complete pending operations, Revoke Friends access hoặc Expire Friends cache để kiểm callback/invalidations. Tester không dùng mô phỏng như native evidence.

Dev quay lại [README](../README.md) để tích hợp game.