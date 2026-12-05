# RiseOn Leaderboard

Dev Unity dùng `com.riseon.leaderboard` để submit điểm, đọc trang và mở bảng điểm của Google Play Games v2/Game Center. Game dùng key có kiểu được sinh từ Project Settings; pack không lưu điểm gameplay, phát thưởng, tải danh sách bạn hay tạo bảng điểm chung Android/iOS.

## Mục lục

- [Yêu cầu](#yêu-cầu)
- [Cài đặt](#cài-đặt)
- [Tổng quan](#tổng-quan)
- [Hướng dẫn nhanh](#hướng-dẫn-nhanh)
- [Thành phần](#thành-phần)
- [Lịch sử thay đổi](#lịch-sử-thay-đổi)
- [Giấy phép](#giấy-phép)

## Yêu cầu

| Phụ thuộc | Cách có | Dev dùng cho |
|---|---|---|
| Unity 6000.3; baseline kiểm 6000.3.19f1 | Unity Hub | Editor, Android, iOS |
| Odin Inspector | Cài thủ công; `ODIN_INSPECTOR` cho target đang dùng | Gate mọi assembly RiseOn; settings |
| Auth 1.0.0 | Tự cài theo package.json | Kết nối, danh tính và session native |
| Bootstrapper 2.0.0 | Tự cài | `LeaderboardSdk.Boot` |
| Debug 2.0.0 | Tự cài | Panel board/score trong công cụ dev |
| Utils 5.0.0 | Tự cài | Settings, Undo, CodeRename |
| Google Play Games 2.3.0 | Tự cài từ registry RiseOn | Android; bridge dùng Play Services Games v2 22.1.0 |
| Apple GameKit 4.1.0 + Core 3.3.0, source release 27.0 | Dev iOS cài rõ ràng trên Mac từ artifact native đã build | Adapter Game Center và liên kết native |
| Các Unity modules trong package.json | Tự cài | JNI, UI Toolkit, ảnh managed |

Dev Android dùng SDK/toolchain theo Unity và cấu hình Play Games của Auth. Dev iOS giữ đúng baseline Apple trên; Windows không kéo Apple SDK tự động vì native hooks của vendor không hỗ trợ host Windows.

## Cài đặt

Dev cấu hình registry bên dưới rồi thêm package vào `Packages/manifest.json`:

<!-- riseon:self-install -->

```json
"com.riseon.leaderboard": "1.0.0"
```

<!-- /riseon:self-install -->

Dev thêm registry để lấy package và các dependency đã phát hành:

```json
"scopedRegistries": [
  {
    "name": "RiseOn",
    "url": "https://upm.riseongamestudio.com",
    "scopes": ["com.riseon", "com.google.play.games"]
  },
  {
    "name": "OpenUPM",
    "url": "https://package.openupm.com",
    "scopes": ["com.google", "com.cysharp", "com.annulusgames"]
  }
]
```

Dev bảo trì dùng Git bằng `https://github.com/riseongamestudio/Leaderboard.git` hoặc local bằng `file:D:/Unity/Projects/Leaderboard` khi chủ động phát triển package.

Dev iOS build native Apple theo [hướng dẫn chính thức](https://github.com/apple/unityplugins/blob/27.0/Documentation/BuildScript.md), rồi thêm hai tarball/local package đúng phiên bản vào manifest trên Mac. Dev không dùng source tarball chưa có native libraries như một artifact sẵn sàng chạy. Repo được khai báo trong metadata: `https://github.com/riseongamestudio/Leaderboard.git`; dev cài phiên bản registry theo manifest ở trên.

## Tổng quan

Dev cấu hình **Project Settings > RiseOn > Leaderboard** hoặc menu **RiseOn/Leaderboard/Settings**. Catalog rỗng hợp lệ; Add không tạo ID console giả. Dev chọn hướng sort của console và từng field, bounds hữu hạn, đơn vị, mapping Android/iOS và Classic/Recurring. Dev đặt Best Score trên console iOS; pack không sửa console.

Dev bấm **Apply** để sinh `Boards.g.cs`, input có fingerprint và runtime catalog. Game nhận `BoardKey<long>` cho một field hoặc key của score struct cụ thể cho hai field. Dev đổi key qua **Preview renames → Refactor usages → Apply**; GUID/định nghĩa/ID không đổi. Dev đọc [quy trình catalog](Editor/README.md) trước khi đổi định nghĩa hoặc xóa board.

Game dùng `AuthSdk` làm nguồn session duy nhất. `LocalOnly` vẫn cho leaderboard boot chuẩn bị adapter, nhưng mọi operation dịch vụ trả `NotAuthenticated`. Game không coi SDK còn cache đăng nhập là quyền dùng dịch vụ.

## Hướng dẫn nhanh

Dev đặt `AuthSdk.Boot` và `LeaderboardSdk.Boot` trong boot plan. Leaderboard khai `Requires(AuthSdk.Boot)`; game không cần gọi authenticate hoặc cài listener native thứ hai.

Dev thêm board `Points`, Apply và chờ compile. Game dùng API có kiểu:

```csharp
using RiseOn.Leaderboard;
using RiseOn.Leaderboard.Generated;

var submitted = await LeaderboardSdk.SubmitAsync(Boards.Points, 120L, metadata: 7, token: token);
var loaded = await LeaderboardSdk.LoadTopAsync(Boards.Points, 25,
    BoardScope.Global, BoardTimeSpan.AllTime, token);
if (loaded.Succeeded) {
    foreach (var entry in loaded.Value.Entries) {
        if ((entry.Flags & BoardRowFlags.InvalidScoreEncoding) is BoardRowFlags.None) {
            long score = entry.Score;
        }
    }
    if (loaded.Value.Next != null) {
        var more = await LeaderboardSdk.LoadMoreAsync(loaded.Value.Next, token);
    }
}
var shown = await LeaderboardSdk.ShowAsync(Boards.Points, token: token);
```

Game truyền count **1–25** cho Top/AroundMe. Game giữ toàn bộ page, kể cả khi SDK trả hơn count; `Next == null` mới xác nhận hết trang. `LoadAroundMeAsync` trả `Unranked` khi chưa có own score. Game dùng rank nguồn nullable; game không suy rank từ index hoặc tên người chơi.

Game kiểm `Succeeded`/`Code`/`Error` và cờ row trước khi dùng dữ liệu. Row giải mã sai giữ `RawScore`/rank; đọc `Score` của row đó ném lỗi rõ ràng. Metadata có mặt phải **1..int.MaxValue**; null không kèm metadata. Tag/context ngoài miền trở thành null kèm `InvalidMetadata`, không mất score/rank.

Game xử lý `UnknownOutcome` bằng quyết định nghiệp vụ của game; cancel sau khi submit đã dispatch không xác nhận server đã nhận hay chưa. `Presented` chỉ xác nhận mở; `Closed` chỉ dùng khi có callback đóng. Game không coi native UI hoặc ACK là bằng chứng best/rank mới.

Game dùng `BoardScope.Friends` trực tiếp, không cần pack Friends. Khi nhận `ConsentRequired`, game đặt nút gọi `RequestFriendsAccessAsync()`, rồi load lại query nếu `Granted`. Android lấy resolution mới từ cùng board/anchor/count/time span; iOS trả `Unsupported` cho lệnh xin quyền riêng. Game giữ nguyên `Denied`/`Restricted`, không chuyển sang Global.

Game dùng Daily/Weekly/AllTime theo semantics từng nền tảng. PGS dùng reset UTC−7; Game Center Classic dùng today/week/allTime. Game Center Recurring chỉ nhận AllTime và cursor khóa occurrence hiện tại. Game không dùng bộ lọc này như season/history API.

Game đăng ký `ObserveInvalidated` để xóa rows/player/ảnh/cursor và dữ liệu dẫn xuất mình đang giữ. Pack chỉ giữ dữ liệu trong RAM; không có persistent leaderboard cache. Đổi account, query mới cùng board, quyền Friends hoặc hết hạn RAM làm cursor stale. Invalidation Friends hiện làm mới toàn bộ cursor để giải phóng các buffer native nhất quán. Game không persist cursor hoặc tự gia hạn dữ liệu khi refresh thất bại.

Tester mở **Leaderboard / Platform boards** trong Debug để chọn board/scope/time/count, Top/Around/Next/Show và xem kết quả. Tester phải xác nhận account hiện tại trước mỗi submit test; panel không có reward/reset score. Tester dùng scenario trong settings khi ở Editor; label **Simulation** phân biệt dữ liệu mô phỏng với nền tảng thật.

Dev xử lý cảnh báo `ROLB001` khi gọi trực tiếp API leaderboard đã bọc. Dev có thể tắt cục bộ bằng `#pragma warning disable ROLB001`; analyzer không bao phủ reflection, Java/Swift tùy ý hoặc mọi data flow liên hàm.

## Thành phần

| Thành phần | Người đọc và nội dung |
|---|---|
| [Runtime/Catalog](Runtime/Catalog/README.md) | Dev cần hiểu packing, version và dữ liệu row |
| [Runtime/Platforms](Runtime/Platforms/README.md) | Dev native kiểm lifecycle, bridge và giới hạn bằng chứng |
| [Editor](Editor/README.md) | Dev thiết lập catalog, ID nguồn, Apply/Refactor/Revert |
| [Tests](Tests/README.md) | Người kiểm chạy EditMode, PlayMode, analyzer và artifact probes |
| [Generator~](https://github.com/riseongamestudio/Leaderboard/blob/v1.0.0/Generator~/README.md) | Người bảo trì rebuild DLL analyzer có pin |

## Lịch sử thay đổi

Dev đọc [CHANGELOG](CHANGELOG.md) để biết bề mặt hiện tại của checkout.

## Giấy phép

Người phân phối đọc [MIT](LICENSE.md); SDK Google/Apple giữ license riêng.