# Probe native cho người kiểm

Người kiểm chép LeaderboardNativeProbe.cs vào Assets của project dùng một lần trước khi chạy LeaderboardEvidence.BuildAndroid/BuildIOS. Probe chạy Auth Boot, Leaderboard Boot và các nhánh NotAuthenticated; không đăng nhập tài khoản hoặc submit khi LocalOnly. AppId 1 trong helper build là dữ liệu probe, không phải console game thật.

Người kiểm giữ log LB_NATIVE_START/LB_NATIVE_READY và trạng thái runtime; marker không xác nhận SignedIn, resource ID, classic submit, pagination hay consent thật. Người kiểm đọc Tests/README.md và Runtime/Platforms/README.md để đối chiếu giới hạn bằng chứng.