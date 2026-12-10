# Kế Hoạch Nâng Cấp Hệ Thống ManagerAttendance

> **Phiên bản tài liệu:** `v2.0` (Cập nhật ngày `10/12/2026`)  
> **Phạm vi:** Tổng kết kết quả hoàn thành **v1.0 (Giai đoạn 1–6)** và lập lộ trình nâng cấp **v2.0 (Giai đoạn 7–11)** nhằm xử lý các tồn đọng bảo mật/phân quyền theo phạm vi tổ chức, hoàn thiện các nghiệp vụ HRMS thực tế, đồng bộ `ConsoleClient` và bổ sung kiểm thử Frontend/E2E.

---

## 1. Tổng Quan Tiến Độ & Mục Tiêu v2.0

### 1.1. Tóm tắt kết quả đã hoàn thành ở v1.0 (Giai đoạn 1–6)

Ở v1.0, hệ thống đã hoàn tất chuyển đổi từ MVP dùng SQL Server sang kiến trúc HRMS Full-Stack chuẩn hóa trên **PostgreSQL 16 + Redis 7 + Hangfire + SignalR + ASP.NET Core 10 + Next.js 16**:

| Giai đoạn | Nội dung chính | Trạng thái |
| :--- | :--- | :---: |
| **Giai đoạn 1** | Nền tảng PostgreSQL (`Npgsql`), `MigrateAsync()`, Docker Compose Full-Stack & Health Checks (`/health`, `/health/ready`) | `[x]` |
| **Giai đoạn 2** | Vá Privilege Escalation & IDOR, JWT + Refresh Token Rotation, Account Lockout, Rate Limiting, RBAC 5 vai trò (`Admin`, `Director`, `HR`, `Manager`, `Employee`), FluentValidation, Serilog | `[x]` |
| **Giai đoạn 3** | Master Data (`Departments`, `Positions`), mở rộng TPH `Employee`, `WorkShifts` & `EmployeeSchedules`, quy trình `LeaveRequests` đa cấp ($\le 3$ ngày / $> 3$ ngày) với `FOR UPDATE`, `OvertimeRequests`, `Holidays` | `[x]` |
| **Giai đoạn 4** | Redis Cache-Aside & Distributed Lock, Hangfire jobs (`23:59` đánh dấu `Absent`/quên Check-out, `02:00` dọn token), SignalR `/hubs/notifications`, `AuditLogs` (`jsonb`), xuất Excel/CSV/PDF | `[x]` |
| **Giai đoạn 5** | WebUI Next.js 16 (14+ trang nghiệp vụ, phân quyền Sidebar + `middleware.ts`, Axios auto refresh token, Recharts, SignalR `NotificationDropdown`) | `[x]` |
| **Giai đoạn 6** | 119 Unit Tests + 7 PostgreSQL Integration Tests (Testcontainers), ESLint/Typecheck/Build WebUI, GitHub Actions CI (`.github/workflows/ci.yml`), `README.md` | `[x]` |

> **Lưu ý nghiệm thu từ v1.0:** 3 hạng mục kiểm thử thực thi môi trường cuối của v1.0 (kiểm chứng runtime các luồng RBAC/Refresh/SignalR/Hangfire, chạy 7 Integration Tests khi có Docker daemon, và xác nhận workflow CI chạy xanh trên GitHub Actions) sẽ được kiểm tra và đóng cùng bộ tiêu chí nghiệm thu của **v2.0**.

### 1.2. Mục tiêu tổng thể của v2.0

1. **Siết chặt bảo mật & phân quyền thực chất (`P0`):** Giới hạn phạm vi dữ liệu cho vai trò `Manager` theo đúng phòng ban/nhân sự quản lý trực tiếp; loại bỏ lưu JWT trong `localStorage`/cookie cờ tự ghi phía client bằng `HttpOnly` Cookie/BFF; sửa quyền truy cập Hangfire Dashboard cho `Admin`; tách sạch cấu hình Production (Swagger, Demo buttons, Redis Auth, Reverse Proxy + TLS).
2. **Hoàn thiện nghiệp vụ chấm công & nghỉ phép chuyên sâu (`P1`):** Bổ sung sửa công thủ công cho HR/Admin, luồng đơn giải trình chấm công, chống gian lận IP/GPS khi Check-in, hỗ trợ ca làm việc qua đêm (`Overnight`), nghỉ nửa ngày (`0.5`), hoàn phép khi hủy đơn đã duyệt và job cấp/chuyển phép đầu năm.
3. **Nâng cấp trải nghiệm tự phục vụ & vận hành (`P1–P2`):** Bổ sung Email Service (`MailKit`) cho luồng Quên/Đặt lại mật khẩu, thông báo SignalR hai chiều khi gửi đơn lên quản lý, trang WebUI quản trị User/Role/Unlock, cho nhân viên tự sửa hồ sơ & đổi Avatar, bảng cấu hình động `SystemSettings` và module Bảng lương (`Payroll`).
4. **Đồng bộ Client & Kiểm thử toàn trình (`P2`):** Nâng cấp `ConsoleClient` theo kịp API mới, bổ sung Frontend Unit Tests (`Vitest`) & E2E Tests (`Playwright`) vào CI/CD.

---

## 2. Đánh Giá Tồn Đọng Hiện Tại (Code-Verified)

Bảng tổng hợp các điểm yếu và khoảng trống nghiệp vụ đã xác minh trực tiếp trong mã nguồn hiện tại:

| Mức độ | Hạng mục | Hiện trạng thực tế trong mã nguồn | Giải pháp mục tiêu (v2.0) |
| :---: | :--- | :--- | :--- |
| **P0** | **Phạm vi dữ liệu `Manager`** | `EmployeeController.GetAll`, `AttendanceController.GetAll`, `LeaveController.GetAllRequests/Approve/Reject`, `OvertimeController.GetAll/Approve/Reject`, `ReportsController` chỉ kiểm tra `RequireManagement` hoặc `CanViewAllAttendance`; `Manager` phòng này vẫn xem/duyệt được dữ liệu phòng khác | Tách `Manager` khỏi nhóm toàn công ty (`Admin`, `Director`, `HR`): bắt buộc lọc theo `DepartmentId` hoặc `DirectManagerId == callerEmployeeId` ở tầng Query & Approval |
| **P0** | **Lưu Token & Middleware WebUI** | `WebUI/src/lib/auth-storage.ts` lưu `jwt_token` & `refresh_token` trong `localStorage` và tự ghi cookie cờ `ma_auth=1`, `ma_role` bằng `document.cookie`; `WebUI/src/middleware.ts` chỉ đọc 2 cookie cờ này nên dễ bị giả mạo phía client (dù API vẫn chặn bằng JWT) | Dùng Next.js BFF Route Handlers (`/api/session/*`) lưu Refresh/Access Token vào cookie `HttpOnly; SameSite=Lax; Secure` (hoặc ký JWT cookie phía server) để Middleware xác thực thật & chống XSS |
| **P0** | **Truy cập `/hangfire`** | `HangfireAdminAuthorizationFilter.cs` kiểm tra `httpContext.User.IsInRole("Admin")`, nhưng `Program.cs` chỉ cấu hình JWT Bearer Header nên mở `/hangfire` trực tiếp trên trình duyệt không gửi được token | Tạo phiên Cookie ngắn hạn / endpoint xác thực chuyên biệt cho Hangfire Dashboard (hoặc token exchange bảo vệ bởi `Admin`) trước khi redirect vào `/hangfire` |
| **P0** | **Production Hardening** | `Program.cs` (dòng 374–379) bật Swagger công khai mọi môi trường; `WebUI/src/app/(auth)/login/page.tsx` (dòng 141–188) luôn hiện nút điền sẵn mật khẩu mẫu; `docker-compose.yml` dùng Redis không mật khẩu & chưa có Reverse Proxy TLS | Bật Swagger theo `Swagger:Enabled` / Development; ẩn demo accounts khi Production; thêm `REDIS_PASSWORD`; bổ sung Nginx/Caddy Reverse Proxy + TLS + `UseForwardedHeaders()` |
| **P1** | **Sửa công & Giải trình công** | `AttendanceController.cs` chỉ có Check-in/out, đánh giá vắng mặt và Delete; `UpdateAttendanceDto` đã khai báo trong `AttendanceDtos.cs` nhưng chưa có endpoint sửa công hay luồng giải trình quên chấm công | Thêm `PUT /api/attendance/{id}` cho HR/Admin; xây dựng luồng `AttendanceCorrectionRequest` cho nhân viên gửi giải trình & Manager/HR duyệt cập nhật bảng công |
| **P1** | **Chống gian lận Check-in** | `CheckInDto` mới chỉ có `Notes`; `AttendanceRecord` chưa lưu IP, tọa độ GPS hay phương thức chấm công | Bổ sung `OfficeLocation` + IP Whitelist / GPS Geofencing (`CheckInIp`, `Latitude`, `Longitude`) với chế độ cảnh báo hoặc chặn ngoài văn phòng |
| **P1** | **Ca làm việc qua đêm** | `WorkShiftService.ValidateShiftTimes` (dòng 215) chặn `endTime <= startTime`; `AttendanceService.CheckOutAsync` (dòng 204) chỉ tính về sớm nếu `vnDeparture.Date == vnArrival.Date` | Thêm `WorkShift.IsOvernight`, cho phép ca vắt qua `00:00` (`22:00–06:00`), sửa logic resolve ca đang mở và tính giờ công/OT xuyên ngày |
| **P1** | **Nghỉ nửa ngày, Hoàn phép & Cộng dồn năm** | `LeaveService.CalculateWorkingDaysByYear` luôn cộng `1m` mỗi ngày làm việc; `CancelRequestAsync` chỉ cho hủy `Pending`/`PendingExecutive` và không hoàn phép; chưa có job đầu năm | Hỗ trợ nghỉ nửa ngày (`0.5` — Sáng/Chiều), cho phép hủy đơn `Approved` trước ngày nghỉ để hoàn `UsedDays` trong Transaction, và thêm Hangfire job `01/01` chuyển phép tồn |
| **P1** | **Email, Quên mật khẩu & Thông báo 2 chiều** | Chưa có SMTP/Email service; `LeaveService.CreateRequestAsync` & `OvertimeService.CreateRequestAsync` chưa gửi SignalR/Notification cho cấp duyệt; chưa có API/UI Forgot & Reset Password | Tích hợp `MailKit` + `mailpit` (dev); thêm `/forgot-password`, `/reset-password`; gửi thông báo realtime 2 chiều (nhân viên $\leftrightarrow$ Manager $\leftrightarrow$ Director) |
| **P1** | **Quản trị User & Self-Service Profile** | API đã có `POST /api/auth/admin/create-user` nhưng WebUI chưa có trang quản lý tài khoản/khóa mở user; `WebUI/src/app/(protected)/profile/page.tsx` chỉ xem thông tin & đổi mật khẩu | Bổ sung API quản lý user (`GET`, gán Role, Unlock, Admin Reset Password) + trang `/users`; thêm `PUT /api/employee/me` & upload Avatar + UI chỉnh sửa trên `/profile` |
| **P2** | **Cấu hình động & Bảng lương** | Ngưỡng `> 3` ngày chuyển Director (`LeaveService.cs` dòng 252) và nhiều tham số đang gắn cứng; chưa có module tính lương | Thêm `SystemSettings` + UI `/settings`; xây dựng module `Payroll` (lương cơ bản, hệ số OT, khấu trừ nghỉ/muộn, Payslip PDF & Excel) |
| **P2** | **ConsoleClient & Frontend/E2E Tests** | `ConsoleClient/Program.cs` chưa xử lý Refresh Token, chưa có menu Leave/OT/Shifts/Reports/Notifications; WebUI chưa có unit test hay E2E test | Đồng bộ `ConsoleClient` với Refresh Token & các module HRMS mới; thêm `Vitest` + `Playwright` và tích hợp `.github/workflows/ci.yml` |

---

## 3. Lộ Trình Nâng Cấp Chi Tiết v2.0 (Giai đoạn 7 → Giai đoạn 11)

### Giai đoạn 7 (`P0`): Siết Chặt Bảo Mật, Phạm Vi `Manager` & Production Hardening

- [x] **Manager Scope Isolation (Phân quyền theo phòng ban / nhóm trực tiếp):**
  - [x] Bổ sung helper xác định phạm vi truy cập ở `AccessScope.cs` & `ClaimsPrincipalExtensions`: `Admin`, `Director`, `HR` có quyền toàn công ty; `Manager` chỉ được xem và thao tác với nhân viên thỏa `e.DepartmentId == manager.DepartmentId` hoặc `e.DirectManagerId == manager.Id` (kể cả trong `GetById`, `AttendanceController.GetByEmployeeId`, `LeaveController.GetRequestById`, `OvertimeController.GetById`, `WorkShiftsController`).
  - [x] Cập nhật `EmployeeService.GetPagedEmployeesAsync`, `AttendanceService.GetPagedAttendanceAsync`, `LeaveService.GetPagedRequestsAsync`, `OvertimeService.GetPagedRequestsAsync` và `ReportService` (`GetDashboardKpiAsync`, `GetMonthlyTimesheetAsync`, Export Excel/CSV/PDF) tự động áp bộ lọc phạm vi khi người gọi chỉ có role `Manager`.
  - [x] Siết quyền duyệt/từ chối ở `LeaveService` & `OvertimeService` và tạo/sửa/thăng bậc/import ở `EmployeeController` / `EmployeeService`: `Manager` không được duyệt đơn hoặc thao tác hồ sơ của nhân viên ngoài phòng ban/nhóm mình quản lý (trả `403 Forbidden` / `ForbiddenAccessException`).
  - [x] Rà soát `NotificationHub` / `NotificationService`: tách SignalR broadcast `EmployeeCheckedIn` theo nhóm phòng ban (`group:dept-management:{departmentId}`) cho `Manager` thay vì phát chung toàn bộ `ManagementGroup` cho mọi `Manager`.

- [x] **Nâng cấp Xác thực WebUI sang `HttpOnly` Cookie (Next.js BFF):**
  - [x] Xây dựng Next.js Route Handlers tại `WebUI/src/app/api/`: `session/login`, `session/register`, `session/refresh`, `session/logout`, `session/me`, `session/hub-token`, `session/hangfire` và `proxy/[...path]` để Access Token & Refresh Token được lưu trong cookie `HttpOnly`, `SameSite=Lax`, `Secure` (Production), không lưu token nhạy cảm vào `localStorage`.
  - [x] Nâng cấp `WebUI/src/middleware.ts` + `jwt-edge.ts` xác minh chữ ký / hiệu lực cookie phiên phía server (thay vì tin cookie `ma_auth=1` và `ma_role` do `document.cookie` tự ghi) và kiểm tra route theo role trước khi render trang được bảo vệ.
  - [x] Cập nhật `WebUI/src/lib/axios.ts`, `WebUI/src/lib/auth-storage.ts`, `WebUI/src/providers/AuthProvider.tsx` và `WebUI/src/hooks/useSignalR.ts` đồng bộ luồng refresh token qua BFF cookie và cấp `accessTokenFactory` qua `/api/session/hub-token` cho SignalR.

- [x] **Sửa cơ chế truy cập Hangfire Dashboard (`/hangfire`) cho `Admin`:**
  - [x] Bổ sung cơ chế xác thực tương thích trình duyệt cho Hangfire Dashboard: endpoint `POST /api/auth/hangfire-session` (kèm BFF `/api/session/hangfire`) chỉ dành cho `Admin` phát hành cookie `HttpOnly` ngắn hạn `ma_hangfire_session` scope `/hangfire`, kèm `HangfireAdminAuthorizationFilter.cs` xác thực JWT cookie hợp lệ thay vì phụ thuộc header `Authorization: Bearer`.
  - [x] Bổ sung nút liên kết mở Hangfire Dashboard (chỉ hiển thị với `Admin`) trong `WebUI/src/components/layout/Sidebar.tsx`.

- [x] **Tách sạch cấu hình Production & Hạ tầng Docker:**
  - [x] Cập nhật `src/ManagerAttendance/Program.cs`: chỉ bật `UseSwagger()` / `UseSwaggerUI()` khi `app.Environment.IsDevelopment()` hoặc cấu hình `Swagger:Enabled == true`; cấu hình `UseForwardedHeaders()` để nhận đúng IP thực qua Reverse Proxy (`X-Forwarded-For`, `X-Forwarded-Proto`).
  - [x] Cập nhật `WebUI/src/app/(auth)/login/page.tsx` & `WebUI/Dockerfile`: ẩn khối nút đăng nhập nhanh tài khoản mẫu (`Seed Data`) trừ khi bật biến `NEXT_PUBLIC_SHOW_DEMO_ACCOUNTS=true` (mặc định `false` khi build Production).
  - [x] Cập nhật `docker-compose.yml`, `docker-compose.dev.yml` và `.env.example`: đặt mật khẩu Redis (`--requirepass ${REDIS_PASSWORD}`), cập nhật `ConnectionStrings__Redis` kèm `password=...`, và bổ sung service Reverse Proxy `nginx` (`deploy/nginx/nginx.conf`) hỗ trợ security headers, TLS reference block và định tuyến WebSocket `/hubs/notifications`.

---

### Giai đoạn 8 (`P1`): Nghiệp Vụ Chấm Công & Nghỉ Phép Nâng Cao

- [x] **Chỉnh sửa công thủ công & Luồng Giải trình chấm công (`AttendanceCorrections`):**
  - [x] Kích hoạt và hoàn thiện API sửa bản ghi chấm công cho `Admin`/`HR`: `PUT /api/attendance/{id}` (kèm `AuditReason`), tự động tính lại `Status`, `LateMinutes`, `EarlyLeaveMinutes`, `WorkingHours`, `OvertimeHours`, invalidate Redis KPI cache và ghi dấu `AuditLog`.
  - [x] Tạo model `AttendanceCorrectionRequest` (`Id`, `EmployeeId`, `AttendanceRecordId?`, `TargetDate`, `RequestedArrivalTime`, `RequestedDepartureTime`, `CorrectionType` [`ForgotCheckIn`, `ForgotCheckOut`, `WrongTime`, `MissingRecord`], `Reason`, `Status` [`Pending`, `Approved`, `Rejected`, `Cancelled`], `ApproverId`, `ApprovedAt`, `ApproverNotes`) + EF Configuration + Migration.
  - [x] Xây dựng `AttendanceCorrectionService`, `AttendanceCorrectionController` (`/api/attendance-corrections`: tạo đơn, xem đơn của tôi, danh sách phân trang theo phạm vi Manager/HR, duyệt/từ chối/hủy) + `FluentValidation`.
  - [x] Khi duyệt đơn giải trình trong **Database Transaction**: tự động tạo mới hoặc cập nhật `AttendanceRecord` tương ứng, tính lại công theo ca trực ngày đó và gửi thông báo SignalR.
  - [x] Bổ sung giao diện gửi giải trình tại `/my-attendance` và tab/màn hình duyệt giải trình + nút sửa công trực tiếp tại `/attendance-management`.

- [x] **Chống gian lận chấm công (IP Whitelist & GPS Geofencing):**
  - [x] Bổ sung entity `OfficeLocation` (`Name`, `Latitude`, `Longitude`, `AllowedRadiusMeters`, `AllowedIpCidrs`, `IsActive`) và mở rộng `AttendanceRecord` (`CheckInIp`, `CheckInLatitude`, `CheckInLongitude`, `CheckOutIp`, `CheckOutLatitude`, `CheckOutLongitude`, `LocationValidationStatus` [`Verified`, `OutsideGeofence`, `UntrustedIp`, `NotProvided`]).
  - [x] Mở rộng `CheckInDto` / `CheckOutDto` nhận tùy chọn `Latitude`, `Longitude`, `DeviceInfo`; cài đặt thuật toán Haversine & CIDR matching ở `AttendanceService` với cấu hình `WarnOnly` (ghi cờ cảnh báo cho Manager/HR xem) hoặc `StrictBlock` (chặn Check-in nếu ngoài vùng cho phép).
  - [x] Cập nhật `WebUI/src/app/(protected)/my-attendance/page.tsx` lấy tọa độ trình duyệt (`navigator.geolocation`) khi cấu hình yêu cầu và hiển thị nhãn xác thực vị trí trên bảng quản lý chấm công.

- [x] **Hỗ trợ Ca làm việc qua đêm (`Overnight Shifts`):**
  - [x] Thêm thuộc tính `bool IsOvernight` vào `WorkShift` và `CreateWorkShiftDto`/`UpdateWorkShiftDto`/`WorkShiftDto` + EF Migration.
  - [x] Cập nhật `WorkShiftService.ValidateShiftTimes`: cho phép `EndTime < StartTime` khi `IsOvernight == true` (ví dụ ca `22:00 – 06:00`), kiểm tra cửa sổ nghỉ giữa ca (`BreakStart`, `BreakEnd`) theo logic vòng qua nửa đêm.
  - [x] Cập nhật `AttendanceService` & `AttendanceRepository`: khi Check-out hoặc giải quyết ca hôm nay, tìm bản ghi mở của nhân viên trong cửa sổ ca (kể cả bản ghi Check-in từ cuối ngày hôm trước chưa Check-out nếu thuộc ca qua đêm), tính đúng `WorkingHours`, `EarlyLeaveMinutes`, `OvertimeHours` và miễn đánh `Absent` sai trong `AttendanceRecurringJobs`.

- [x] **Nâng cấp Quy trình Nghỉ phép (`Half-Day`, Hoàn quỹ phép & Cộng dồn đầu năm):**
  - [x] Thêm `LeaveSession` (`FullDay`, `Morning`, `Afternoon`) vào `LeaveRequest` và `CreateLeaveRequestDto`: hỗ trợ xin nghỉ **0.5 ngày** khi `StartDate == EndDate`, tính `TotalDays = 0.5m` (kiểm tra trùng ca sáng/chiều thay vì chặn cả ngày nếu xin 2 buổi khác nhau).
  - [x] Bổ sung luồng **Hủy đơn đã duyệt** (`PUT /api/leave/requests/{id}/cancel`): cho phép nhân viên hủy đơn `Approved` nếu `StartDate > today` (hoặc HR/Admin hủy thu hồi), thực hiện hoàn lại `UsedDays` trong **PostgreSQL Transaction + `SELECT ... FOR UPDATE`** và ghi Audit Log.
  - [x] Tạo Hangfire recurring job `annual-leave-rollover` (chạy `05 00 1 1 *` UTC+7 hằng năm): tự động tạo `LeaveBalance` năm mới cho tất cả nhân viên đang hoạt động, hỗ trợ cộng dồn phép năm cũ (`CarryOverDays` tối đa theo cấu hình) và ghi nhận `CarryOver` rõ ràng.

---

### Giai đoạn 9 (`P1`): Thông Báo Hai Chiều, Email/Quên Mật Khẩu, Quản Trị User & Self-Service Profile

- [ ] **Tích hợp Email Service (`MailKit`) & Hangfire Background Email Queue:**
  - [ ] Thêm package `MailKit` vào `Directory.Packages.props` và `ManagerAttendance.csproj`; khai báo `SmtpSettings` trong `appsettings.json`, `.env.example`, `docker-compose.yml`.
  - [ ] Xây dựng `IEmailService` / `MailKitEmailService` kèm template HTML sạch cho: Quên mật khẩu, Chào mừng nhân viên mới (kèm link đặt mật khẩu lần đầu thay vì mật khẩu mặc định cố định), Thông báo kết quả duyệt đơn Leave/OT/Giải trình.
  - [ ] Đẩy tác vụ gửi email qua `IBackgroundJobClient.Enqueue(...)` của Hangfire để không làm chậm HTTP response và tự động retry khi SMTP gián đoạn; thêm service `mailpit` vào `docker-compose.dev.yml` để test gửi email local.

- [ ] **Luồng Quên mật khẩu & Đặt lại mật khẩu (`Forgot / Reset Password`):**
  - [ ] Bổ sung `POST /api/auth/forgot-password` (dùng `UserManager.GeneratePasswordResetTokenAsync`, luôn trả `200 OK` chung chung chống dò email, gắn rate-limit `auth-strict`) và `POST /api/auth/reset-password` (đổi mật khẩu và thu hồi toàn bộ `RefreshTokens` đang hoạt động của user).
  - [ ] Tạo trang `WebUI/src/app/(auth)/forgot-password/page.tsx` và `WebUI/src/app/(auth)/reset-password/page.tsx`, bổ sung liên kết *"Quên mật khẩu?"* trên `WebUI/src/app/(auth)/login/page.tsx`.

- [ ] **Thông báo Hai chiều (SignalR + `Notifications`):**
  - [ ] Khi nhân viên tạo mới `LeaveRequest`, `OvertimeRequest` hoặc `AttendanceCorrectionRequest`: tự động tìm `DirectManager.UserId` (fallback sang các Manager cùng `DepartmentId` hoặc HR nếu chưa gán `DirectManagerId`) và gọi `INotificationService.NotifyUserAsync` để chuông thông báo & Toast của người duyệt nhảy realtime.
  - [ ] Khi đơn nghỉ phép `> 3` ngày được Manager duyệt chuyển lên `PendingExecutive`: gửi thêm thông báo realtime tới các tài khoản `Director` (và/hoặc `Admin`) để vào phê duyệt cuối.
  - [ ] Cập nhật `useSignalR.ts` lắng nghe sự kiện liên quan đến `AttendanceCorrectionRequest` và invalidate query cache tương ứng.

- [ ] **Quản trị Tài khoản & Phân quyền (`User Management`):**
  - [ ] Mở rộng `AuthController` / `IAuthService`: thêm `GET /api/auth/users` (phân trang, tìm kiếm, hiển thị trạng thái Lockout, Role, liên kết Employee), `PUT /api/auth/users/{userId}/roles` (Admin phân quyền; HR không thể gán/thu hồi `Admin`/`Director`), `POST /api/auth/users/{userId}/unlock` (mở khóa Lockout) và `POST /api/auth/users/{userId}/toggle-active`.
  - [ ] Xây dựng trang `WebUI/src/app/(protected)/users/page.tsx` (tích hợp cả `POST /api/auth/admin/create-user` hiện có, đổi vai trò, mở khóa tài khoản) và thêm mục menu trong `Sidebar.tsx` + `middleware.ts` cho `Admin`/`HR`.

- [ ] **Hồ sơ Tự phục vụ (`Self-Service Profile`) & Upload Avatar:**
  - [ ] Bổ sung `PUT /api/employee/me` (chỉ cho phép nhân viên tự sửa `PhoneNumber`, `Address`, `DateOfBirth`, `Gender` — tuyệt đối không cho tự sửa `Band`, `DepartmentId`, `PositionId`, `IsActive`, `EmploymentStatus`).
  - [ ] Bổ sung `POST /api/employee/me/avatar` (kiểm tra magic bytes / MIME `image/jpeg`, `image/png`, `image/webp`, giới hạn $\le 2\text{ MB}$, lưu vào volume `/app/uploads/avatars` hoặc Object Storage và cập nhật `Employee.AvatarUrl`).
  - [ ] Nâng cấp `WebUI/src/app/(protected)/profile/page.tsx` hỗ trợ chỉnh sửa thông tin cá nhân, tải lên ảnh đại diện và hiển thị avatar trên `Topbar.tsx` / danh sách nhân viên.

---

### Giai đoạn 10 (`P2`): Cấu Hình Hệ Thống Động (`SystemSettings`) & Module Bảng Lương (`Payroll`)

- [ ] **Bảng Cấu hình Hệ thống Động (`SystemSettings`):**
  - [ ] Tạo entity `SystemSetting` (`Key` PK, `Value`, `ValueType`, `Category`, `Description`, `UpdatedAt`, `UpdatedBy`), seed các cấu hình mặc định:
    - `Leave.ExecutiveApprovalThresholdDays` (mặc định `3`)
    - `Leave.MaxAnnualCarryOverDays` (mặc định `5`)
    - `Attendance.EnforceLocationCheck` (`Disabled` / `WarnOnly` / `StrictBlock`)
    - `Attendance.DefaultTimeZoneId` (`Asia/Ho_Chi_Minh`)
    - `Payroll.StandardWorkingDaysPerMonth` (mặc định `22`), `Payroll.OtWeekdayRate` (`1.5`), `Payroll.OtWeekendRate` (`2.0`), `Payroll.OtHolidayRate` (`3.0`)
  - [ ] Xây dựng `ISystemSettingService` có Redis Cache-Aside (invalidate ngay khi Admin cập nhật) và tiêm vào `LeaveService`, `AttendanceService`, `PayrollService`.
  - [ ] Tạo `SettingsController` (`GET /api/settings`, `PUT /api/settings` chỉ `Admin`) và trang `WebUI/src/app/(protected)/settings/page.tsx`.

- [ ] **Module Tính Lương & Phiếu Lương (`Payroll`):**
  - [ ] Thiết kế schema PostgreSQL mới + Migration:
    - `EmployeeSalary`: `EmployeeId`, `BaseSalary`, `AllowanceAmount`, `Currency`, `EffectiveFrom`, `IsActive`.
    - `PayrollRun`: `Year`, `Month`, `DepartmentId?`, `Status` (`Draft`, `Finalized`, `Paid`), `TotalGross`, `TotalNet`, `FinalizedBy`, `FinalizedAt`.
    - `PayrollItem`: `PayrollRunId`, `EmployeeId`, `BaseSalary`, `StandardDays`, `PaidDays`, `UnpaidLeaveDays`, `AbsentDays`, `TotalLateMinutes`, `OvertimeHours`, `Allowances`, `OvertimePay`, `Deductions`, `GrossPay`, `NetPay`, `Notes`.
  - [ ] Xây dựng `PayrollService` & `PayrollController` (`/api/payroll`): thiết lập mức lương nhân viên (`Admin`/`HR`), chạy tính bảng lương tháng từ dữ liệu `ReportService.GetMonthlyTimesheetAsync` + `OvertimeRequests`, chốt kỳ lương (`Finalized` khóa chỉnh sửa), xem phiếu lương cá nhân (`/api/payroll/my-payslips`), xuất bảng lương tổng hợp Excel (`MiniExcel`) và xuất phiếu lương PDF cá nhân (`QuestPDF`).
  - [ ] Tạo giao diện `WebUI/src/app/(protected)/payroll/page.tsx` cho HR/Director/Admin quản lý kỳ lương và nhân viên xem/tải phiếu lương cá nhân.

---

### Giai đoạn 11 (`P2`): Đồng Bộ `ConsoleClient`, Kiểm Thử Frontend/E2E & Nghiệm Thu CI/CD

- [ ] **Nâng cấp `src/ManagerAttendance/ConsoleClient/Program.cs`:**
  - [ ] Lưu cả `RefreshToken` khi đăng nhập; tự động gọi `POST /api/auth/refresh-token` khi gặp `401 Unauthorized` và gọi `POST /api/auth/logout` khi chọn đăng xuất.
  - [ ] Bổ sung menu cho đầy đủ chức năng cốt lõi: Gửi/Xem/Hủy đơn Nghỉ phép, Tăng ca (OT), Giải trình chấm công; Duyệt/Từ chối đơn (cho Management); Xem ca làm & lịch trực cá nhân; Xem bảng công tháng & thông báo chưa đọc.

- [ ] **Mở rộng Backend Unit Tests & Integration Tests:**
  - [ ] Bổ sung Unit Tests (`NUnit`, `Moq`, `Shouldly`) trong `tests/ManagerAttendance.Tests` cho: Manager scope isolation, sửa công & duyệt giải trình công, Geofencing/IP check-in, ca qua đêm, nghỉ nửa ngày & hoàn quỹ phép, Forgot/Reset password, `SystemSettingService` và tính toán `PayrollService`.
  - [ ] Bổ sung PostgreSQL Integration Tests (`Testcontainers.PostgreSql`) trong `tests/ManagerAttendance.IntegrationTests` cho: Manager cross-department access denial (`403`), duyệt giải trình công & hoàn quỹ phép đồng thời (`FOR UPDATE`), và quy trình chốt kỳ lương.

- [ ] **Thiết lập Frontend Unit Tests & E2E Tests:**
  - [ ] Cài đặt `vitest`, `@testing-library/react`, `@testing-library/jest-dom` trong `src/ManagerAttendance/WebUI` để kiểm thử các hook/form/component phân quyền quan trọng (`Sidebar`, `login`, form `leave`, `profile`).
  - [ ] Cài đặt `@playwright/test` để chạy E2E smoke suite cho các luồng chính: Login $\rightarrow$ Check-in $\rightarrow$ Gửi đơn Leave/Giải trình $\rightarrow$ Manager/Director Approve $\rightarrow$ Xuất báo cáo.
  - [ ] Cập nhật `.github/workflows/ci.yml`: thêm bước `npm run test` (Vitest) trong job `webui` và job `e2e` (chạy Playwright với Docker Compose stack hoặc mock/test backend).

- [ ] **Đồng bộ Tài liệu & Swagger OpenAPI:**
  - [ ] Cập nhật `README.md` (bảng API endpoints, phân quyền chi tiết, biến môi trường SMTP/Redis/Reverse Proxy, hướng dẫn chạy tests v2.0).
  - [ ] Cập nhật mô tả Swagger tại `Program.cs` và `[SwaggerOperation]` cho toàn bộ Controller/Endpoint mới.

---

## 4. Danh Sách Tổng Hợp File Dự Kiến Chỉnh Sửa & Thêm Mới

### 4.1. Backend (`src/ManagerAttendance`)
- **Chỉnh sửa:**
  - `Program.cs`, `ManagerAttendance.csproj`, `Directory.Packages.props`, `appsettings.json`, `appsettings.Development.json`, `DatabaseSeeder.cs`
  - `Common/ClaimsPrincipalExtensions.cs`, `Common/CacheKeys.cs`, `Configuration/MappingProfile.cs`, `Configuration/HangfireAdminAuthorizationFilter.cs`
  - `Models/ApplicationDbContext.cs`, `Models/AttendanceRecord.cs`, `Models/WorkShift.cs`, `Models/LeaveRequest.cs`, `Models/LeaveBalance.cs`
  - `Interceptors/AuditSaveChangesInterceptor.cs` *(bổ sung audit cho `AttendanceCorrectionRequest`, `OfficeLocation`, `SystemSetting`, `PayrollRun`, `EmployeeSalary`)*
  - `Controllers/AuthController.cs`, `EmployeeController.cs`, `AttendanceController.cs`, `LeaveController.cs`, `OvertimeController.cs`, `ReportsController.cs`
  - `Services/AuthService.cs`, `EmployeeService.cs`, `AttendanceService.cs`, `WorkShiftService.cs`, `LeaveService.cs`, `OvertimeService.cs`, `ReportService.cs`, `NotificationService.cs`
  - `Repositories/` (`IUnitOfWork.cs`, `UnitOfWork.cs`, `EmployeeRepository.cs`, `AttendanceRepository.cs`, `LeaveRepository.cs`, `OvertimeRepository.cs`)
  - `BackgroundJobs/AttendanceRecurringJobs.cs`
- **Thêm mới:**
  - `Models/` (`AttendanceCorrectionRequest.cs`, `OfficeLocation.cs`, `SystemSetting.cs`, `EmployeeSalary.cs`, `PayrollRun.cs`, `PayrollItem.cs`)
  - `Configuration/` (Fluent API configurations cho các entity mới + `SmtpSettings.cs`)
  - `DTOs/` (`AttendanceCorrectionDtos.cs`, `UserManagementDtos.cs`, `SettingDtos.cs`, `PayrollDtos.cs`)
  - `Validators/` (Validators cho Correction, Forgot/Reset Password, Self-Service Profile, OfficeLocation, SystemSetting, Payroll)
  - `Repositories/` (`AttendanceCorrectionRepository.cs`, `OfficeLocationRepository.cs`, `SystemSettingRepository.cs`, `PayrollRepository.cs` + Interfaces)
  - `Services/` (`MailKitEmailService.cs`, `AttendanceCorrectionService.cs`, `SystemSettingService.cs`, `PayrollService.cs`, `EmployeeScopeService.cs` + Interfaces)
  - `Controllers/` (`AttendanceCorrectionsController.cs`, `OfficeLocationsController.cs`, `SettingsController.cs`, `PayrollController.cs`)
  - `BackgroundJobs/LeaveRolloverJob.cs`
  - `Migrations/` *(EF Core PostgreSQL migrations cho v2.0)*

### 4.2. Frontend (`src/ManagerAttendance/WebUI`)
- **Chỉnh sửa:**
  - `package.json`, `next.config.mjs`, `src/middleware.ts`, `src/lib/axios.ts`, `src/lib/auth-storage.ts`, `src/types/index.ts`
  - `src/providers/AuthProvider.tsx`, `src/hooks/useSignalR.ts`, `src/hooks/useAuth.ts`, `src/hooks/useAttendance.ts`, `src/hooks/useLeave.ts`
  - `src/components/layout/Sidebar.tsx`, `src/components/layout/Topbar.tsx`
  - `src/app/(auth)/login/page.tsx`, `src/app/(protected)/profile/page.tsx`, `src/app/(protected)/my-attendance/page.tsx`, `src/app/(protected)/attendance-management/page.tsx`, `src/app/(protected)/leave/page.tsx`, `src/app/(protected)/shifts/page.tsx`
- **Thêm mới:**
  - `src/app/api/session/` (`login/route.ts`, `refresh/route.ts`, `logout/route.ts`, `me/route.ts`, `hub-token/route.ts`)
  - `src/app/(auth)/forgot-password/page.tsx`, `src/app/(auth)/reset-password/page.tsx`
  - `src/app/(protected)/users/page.tsx`, `src/app/(protected)/settings/page.tsx`, `src/app/(protected)/payroll/page.tsx`
  - `src/hooks/` (`useCorrections.ts`, `useUsers.ts`, `useSettings.ts`, `usePayroll.ts`)
  - `vitest.config.ts`, `playwright.config.ts`, thư mục `tests/` (Vitest + Playwright E2E)

### 4.3. ConsoleClient, DevOps & Tests
- **Chỉnh sửa:** `src/ManagerAttendance/ConsoleClient/Program.cs`, `docker-compose.yml`, `docker-compose.dev.yml`, `.env.example`, `.github/workflows/ci.yml`, `README.md`
- **Thêm mới:** `deploy/nginx/` hoặc `deploy/caddy/` (Reverse Proxy TLS config), các file test mới trong `tests/ManagerAttendance.Tests/` và `tests/ManagerAttendance.IntegrationTests/`

---

## 5. Tiêu Chí Nghiệm Thu (Verification Checklist v2.0)

### 5.1. Bảo mật & Phân quyền (`Giai đoạn 7`)
- [ ] `Manager` phòng `DEV` gọi `GET /api/employee`, `GET /api/attendance`, `GET /api/leave/requests`, `GET /api/overtime`, `GET /api/reports/monthly-timesheet` chỉ nhận dữ liệu thuộc phòng ban/nhóm của mình; cố tình gọi `GET`/`Approve`/`Reject` đối với nhân viên phòng `QA` trả về `403 Forbidden`.
- [ ] Đăng nhập WebUI không lưu Access/Refresh Token trong `localStorage`; token nằm trong `HttpOnly` cookie; chỉnh sửa cookie giả phía client không vượt qua được `middleware.ts`.
- [ ] Tài khoản `Admin` mở được Hangfire Dashboard (`/hangfire`) trên trình duyệt thông qua phiên xác thực an toàn; các role khác bị từ chối.
- [ ] Khi chạy với `ASPNETCORE_ENVIRONMENT=Production`: Swagger UI tắt (trừ khi bật cờ cấu hình), trang `/login` không hiển thị mật khẩu mẫu, Redis yêu cầu xác thực mật khẩu và Nginx/Caddy phục vụ HTTPS + WebSocket `/hubs/notifications`.

### 5.2. Nghiệp vụ Chấm công, Nghỉ phép & Vận hành (`Giai đoạn 8–10`)
- [ ] Nhân viên gửi đơn giải trình quên Check-in/Check-out $\rightarrow$ Manager/HR duyệt $\rightarrow$ `AttendanceRecord` được tạo/cập nhật đúng công theo ca và ghi dấu `AuditLogs`.
- [ ] Check-in ngoài vùng GPS hoặc ngoài IP cho phép bị gắn cờ hoặc chặn đúng theo chính sách trong `SystemSettings`.
- [ ] Ca làm việc qua đêm (`22:00 – 06:00`) tính đúng trạng thái đi muộn, về sớm, giờ công ròng và không bị job `23:59` đánh `Absent` nhầm.
- [ ] Nghỉ nửa ngày (`0.5` ngày) trừ đúng `0.5` ngày vào `LeaveBalances`; hủy đơn `Approved` hoàn lại `UsedDays` an toàn khi chạy đồng thời (`FOR UPDATE`).
- [ ] Luồng Quên mật khẩu gửi email qua SMTP (`mailpit` ở dev), đặt lại mật khẩu thành công và thu hồi toàn bộ Refresh Token cũ.
- [ ] Nhân viên sửa thông tin cá nhân (`PUT /api/employee/me`) & upload Avatar thành công; Admin/HR tạo user, đổi Role và mở khóa Lockout từ trang `/users`.
- [ ] Chạy kỳ lương tháng ở `/payroll` khớp với số liệu bảng công tháng + OT + nghỉ không lương và xuất được Payslip PDF + Excel.

### 5.3. Build, Kiểm thử & CI/CD (`Giai đoạn 11`)
- [ ] `dotnet build ManagerAttendance.slnx --configuration Release` đạt 0 errors.
- [ ] `dotnet test tests/ManagerAttendance.Tests/ManagerAttendance.Tests.csproj` pass 100%.
- [ ] `dotnet test tests/ManagerAttendance.IntegrationTests/ManagerAttendance.IntegrationTests.csproj` pass 100% với PostgreSQL Testcontainers.
- [ ] Tại `src/ManagerAttendance/WebUI`: `npm run lint`, `npm run typecheck`, `npm run build`, `npm run test` (Vitest) và `npx playwright test` pass 100%.
- [ ] `docker compose up -d --build` khởi chạy toàn bộ stack ở trạng thái `healthy` và `.github/workflows/ci.yml` xanh toàn bộ jobs.
