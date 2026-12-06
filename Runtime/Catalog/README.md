# Catalog và score

Dev tạo key từ settings, không truyền resource ID từ game. Dev giữ GUID và definition version của board đã dùng; key rename không đổi hai giá trị đó. Dev tạo board/resource mới khi đổi bounds, đơn vị, hướng hoặc score type/fields. Settings giữ ownership cấu hình của resource đã ghi bằng **Apply catalog and outputs** để xóa row không cho tái sử dụng ID với định nghĩa khác.

Dev dùng integer đã quy đổi đơn vị, ví dụ milliseconds. Mỗi field có digit `x-min` khi hướng cùng console, hoặc `max-x` khi ngược hướng. Hai field dùng `digit1*(max2-min2+1)+digit2`. Validator dùng BigInteger cho toàn miền; encode/decode không qua double và không clamp. Runtime checked cả khi radix là 2^63 sau một field hằng.

Game kiểm row.Flags trước khi đọc Score. Encoding ngoài miền giữ raw/rank và không cung cấp decoded score giả. Game dùng metadata nullable dương; metadata không tham gia sort và không chắc cập nhật khi server giữ best cũ.

Game nối trang theo board/player identity và cập nhật row lặp bằng dữ liệu mới. Rank là giá trị nền tảng trả, không phải thứ tự tuyệt đối do pack tính. Game bỏ dữ liệu khi nhận invalidation; page/cursor không phải snapshot hoặc dữ liệu để save.

Dev quay lại [README](../../README.md) để xem API.