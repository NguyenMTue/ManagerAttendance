# ManagerAttendance — Hệ Thống Quản Lý Nhân Sự & Chấm Công Doanh Nghiệp (HRMS)

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![PostgreSQL 16](https://img.shields.io/badge/PostgreSQL-16-4169E1?logo=postgresql&logoColor=white)](https://www.postgresql.org/)
[![Redis 7](https://img.shields.io/badge/Redis-7-DC382D?logo=redis&logoColor=white)](https://redis.io/)
[![Next.js 16](https://img.shields.io/badge/Next.js-16.3.5-000000?logo=nextdotjs)](https://nextjs.org/)
[![NUnit](https://img.shields.io/badge/Unit_Tests-119_Passed-22C55E?logo=nunit)](https://nunit.org/)

**ManagerAttendance** là hệ thống Quản lý Nhân sự, Chấm công, Ca làm việc, Nghỉ phép/Tăng ca và Báo cáo doanh nghiệp (**HRMS**). Hệ thống sử dụng kiến trúc Full-Stack hiện đại gồm **ASP.NET Core 10 Web API**, **PostgreSQL 16**, **Redis 7**, **Hangfire**, **SignalR** và **Next.js 16 WebUI**, đóng gói đồng bộ qua Docker Compose.

---

## Kiến Trúc Hệ Thống

```mermaid
flowchart LR
    User["Người dùng / Trình duyệt"] --> WebUI["Next.js 16 WebUI (:3000)"]
    WebUI -->|REST API + JWT Bearer| API["ASP.NET Core 10 API (:5000)"]
    WebUI <-->|WebSocket + access_token| SignalR["SignalR NotificationHub (/hubs/notifications)"]
    API <-->|EF Core 10 / Npgsql (UTC, TPH, jsonb)| Postgres[("PostgreSQL 16 (:5432)")]
    API <-->|Cache-Aside + Distributed Lock| Redis[("Redis 7 (:6379)")]
    API --> Hangfire["Hangfire Worker & Dashboard (/hangfire)"]
    Hangfire --> Postgres
    API -->|AuditSaveChangesInterceptor| Postgres
```

---

## Tính Năng Chính

### 1. Xác Thực, Bảo Mật & Phân Quyền (RBAC 5 Vai Trò)
- **JWT Bearer + Single-Use Refresh Token Rotation**: Tự động xoay vòng token (`POST /api/auth/refresh-token`), phát hiện tái sử dụng token đã thu hồi và vô hiệu hóa toàn bộ phiên đăng nhập.
- **Bảo vệ chống Leo thang đặc quyền & IDOR**: `POST /api/auth/register` luôn ép cứng vai trò `Employee`; chỉ `Admin`/`HR` có thể tạo tài khoản nội bộ (`POST /api/auth/admin/create-user`); các endpoint hồ sơ, chấm công và bảng công kiểm soát chặt quyền sở hữu.
- **Account Lockout & Rate Limiting**: Khóa tài khoản tạm thời sau 5 lần đăng nhập sai (`15` phút) và giới hạn tần suất request (`auth-strict`, `api-general`).
- **5 Vai Trò Hệ Thống**: `Admin`, `Director`, `HR`, `Manager`, `Employee`.

### 2. Tổ Chức & Nhân Sự (TPH + Import Excel)
- **Master Data**: Quản lý Phòng ban (`Departments`), Chức vụ (`Positions`) phân cấp `Level 1..20`, và sơ đồ người quản lý trực tiếp (`DirectManagerId`).
- **Kế thừa TPH (Table-Per-Hierarchy)** trong PostgreSQL cho `Developer`, `QA`, `Manager` với đầy đủ mã nhân viên, trạng thái lao động (`Active`, `Probation`, `Terminated`), nâng bậc (`Promote`) và vô hiệu hóa tài khoản.
- **Import Excel hàng loạt có Dry-Run**: Hỗ trợ cả cột Tiếng Việt & Tiếng Anh (`FileExcel/`), tự động kiểm tra hợp lệ trước khi lưu trong **Database Transaction**.

### 3. Ca Làm Việc & Chấm Công Thông Minh
- **WorkShift & Schedule Engine**: Hỗ trợ nhiều ca làm việc (`STD-OFFICE`, `MORNING-EARLY`, v.v.), khung nghỉ trưa (`BreakStart`/`BreakEnd`), biên độ đi muộn (`GracePeriodMinutes`) và lịch trực riêng cho từng nhân viên.
- **Chấm công chuẩn múi giờ Việt Nam (`UTC+7`)**: Lưu trữ `DateTime` chuẩn **UTC** trong PostgreSQL, tự động tính `LateMinutes`, `EarlyLeaveMinutes`, giờ công ròng (`WorkingHours`) trừ nghỉ trưa và `OvertimeHours` thực tế.
- **Distributed Lock (Redis / SemaphoreSlim fallback)**: Chống double check-in / double check-out khi có nhiều request đồng thời.

### 4. Quy Trình Nghỉ Phép, Tăng Ca & Ngày Lễ
- **Nghỉ phép đa cấp (`LeaveRequests`)**:
  - Đơn $\le 3$ ngày làm việc: `Manager` duyệt trực tiếp.
  - Đơn $> 3$ ngày làm việc: `Manager` thông qua (`PendingExecutive`) $\rightarrow$ `Director`/`Admin` phê duyệt cuối cùng.
  - Trừ quỹ phép (`LeaveBalances`) theo từng năm dương lịch trong **Transaction + `SELECT ... FOR UPDATE`** chống âm phép khi duyệt đồng thời, tự động loại trừ cuối tuần và ngày lễ (`Holidays`).
- **Tăng ca (`OvertimeRequests`) & Ngày lễ (`Holidays`)**: Quản lý ngày lễ định kỳ hằng năm, tính giờ dự kiến/thực tế khi Check-out.

### 5. Realtime, Background Jobs, Audit Logs & Xuất Báo Cáo
- **SignalR (`/hubs/notifications`)**: Đẩy thông báo realtime khi nhân viên Check-in hoặc khi đơn Leave/OT được duyệt/từ chối, đồng bộ UI NotificationDropdown và Toast toàn cục.
- **Hangfire Background Jobs (`/hangfire` - Admin only)**:
  - `23:59` hằng ngày (`Asia/Ho_Chi_Minh`): tự động đánh dấu `Absent` cho nhân viên không đi làm và không có đơn nghỉ phép/ngày lễ, đồng thời gửi cảnh báo quên Check-out (idempotent).
  - `02:00` hằng ngày: dọn dẹp `RefreshTokens` hết hạn/đã thu hồi quá hạn.
- **Audit Log `jsonb`**: Ghi nhận tự động mọi thao tác tạo/sửa/xóa/duyệt kèm giá trị trước/sau (`OldValues`, `NewValues`) và IP người gọi (`GET /api/audit-logs` - `Admin`/`Director`).
- **Báo cáo & Xuất File (`ReportsController`)**: Dashboard KPI phân tách theo vai trò, Bảng công tháng và xuất trực tiếp **Excel (`.xlsx` - MiniExcel)**, **CSV** (chống Formula Injection) và **PDF (QuestPDF)** theo cơ chế streaming.

---

## Công Nghệ Sử Dụng

| Thành phần | Công nghệ / Thư viện |
| :--- | :--- |
| **Backend API** | .NET 10.0, ASP.NET Core Web API, AutoMapper 16.1, FluentValidation 12.1, Serilog 9.0 |
| **Database & ORM** | PostgreSQL 16 (`Npgsql.EntityFrameworkCore.PostgreSQL` 10.0), EF Core Migrations |
| **Cache & Locking** | Redis 7 (`StackExchange.Redis` 2.11, `Microsoft.Extensions.Caching.StackExchangeRedis`) |
| **Jobs & Realtime** | Hangfire (`Hangfire.PostgreSql` 1.21), ASP.NET Core SignalR |
| **Import / Export** | `ExcelDataReader`, `MiniExcel`, `QuestPDF` |
| **Frontend WebUI** | Next.js 16.3.5 (App Router + Turbopack + Standalone), React 19.3, TypeScript 6, Tailwind CSS v4, TanStack Query, React Hook Form, Zod, Recharts, `@microsoft/signalr` |
| **Testing** | NUnit 4, Moq, Shouldly, `Microsoft.AspNetCore.Mvc.Testing`, `Testcontainers.PostgreSql` 4.3, ESLint 9 (`eslint-config-next`) |
| **Container & CI** | Docker, Docker Compose, GitHub Actions (`.github/workflows/ci.yml`) |

---

## Hướng Dẫn Cài Đặt & Chạy Dự Án

### Cách 1: Chạy Toàn Bộ Hệ Thống Bằng Docker Compose (Khuyên dùng)

1. Tạo file `.env` từ mẫu:
   ```bash
   cp .env.example .env
   ```
   *(Nên thay đổi `JWT_SECRET` và `POSTGRES_PASSWORD` trước khi triển khai production).*

2. Khởi chạy đồng bộ PostgreSQL, Redis, Backend API và Next.js WebUI:
   ```bash
   docker compose up -d --build
   ```

3. Kiểm tra trạng thái container:
   ```bash
   docker compose ps
   ```

**Các địa chỉ truy cập sau khi khởi động:**

| Dịch vụ | URL | Mô tả |
| :--- | :--- | :--- |
| **Frontend WebUI** | http://localhost:3000 | Giao diện quản trị & chấm công Next.js |
| **Backend Swagger UI** | http://localhost:5000 | Tài liệu API tương tác (OpenAPI v1 + JWT Authorize) |
| **Health Liveness** | http://localhost:5000/health | Kiểm tra tiến trình API |
| **Health Readiness** | http://localhost:5000/health/ready | Kiểm tra kết nối thực tế PostgreSQL & Redis |
| **Hangfire Dashboard** | http://localhost:5000/hangfire | Theo dõi Background Jobs (Chỉ `Admin`) |
| **SignalR Hub** | `ws://localhost:5000/hubs/notifications` | WebSocket thông báo realtime |

---

### Cách 2: Chạy Local Development (Hạ Tầng Docker + Code Host)

**Yêu cầu:** .NET 10 SDK (`10.0.201+`), Node.js `22+`, Docker Desktop.

1. Khởi chạy `PostgreSQL` và `Redis` cho môi trường dev:
   ```bash
   docker compose -f docker-compose.dev.yml up -d
   ```

2. Chạy Backend API (tự động migrate PostgreSQL & seed dữ liệu ở lần chạy đầu):
   ```bash
   dotnet run --project src/ManagerAttendance/ManagerAttendance.csproj
   ```

3. Mở Terminal thứ hai để chạy Frontend WebUI:
   ```bash
   cd src/ManagerAttendance/WebUI
   npm install
   npm run dev
   ```

4. *(Tùy chọn)* Chạy Console Client:
   ```bash
   dotnet run --project src/ManagerAttendance/ConsoleClient/ConsoleClient.csproj
   ```

---

## Biến Môi Trường (`.env.example`)

| Biến | Mặc định (`.env.example`) | Mô tả |
| :--- | :--- | :--- |
| `POSTGRES_USER` | `postgres` | Tên đăng nhập PostgreSQL |
| `POSTGRES_PASSWORD` | `YourStrongPassword123!` | Mật khẩu PostgreSQL |
| `POSTGRES_DB` | `ManagerAttendanceDb` | Tên database PostgreSQL |
| `POSTGRES_PORT` | `5432` | Cổng ánh xạ PostgreSQL ra host |
| `REDIS_PORT` | `6379` | Cổng ánh xạ Redis ra host |
| `API_PORT` | `5000` | Cổng Backend Web API |
| `ASPNETCORE_ENVIRONMENT` | `Development` | Môi trường chạy ASP.NET Core (`Development` / `Production`) |
| `JWT_SECRET` | `SuperSecretKeyForManagerAttendanceApp123!` | Khóa ký JWT (tối thiểu 32 ký tự UTF-8) |
| `JWT_ISSUER` | `ManagerAttendanceAPI` | JWT Issuer hợp lệ |
| `JWT_AUDIENCE` | `ManagerAttendanceClients` | JWT Audience hợp lệ |
| `JWT_EXPIRY_MINUTES` | `15` | Thời hạn Access Token (phút) |
| `JWT_REFRESH_TOKEN_EXPIRY_DAYS` | `7` | Thời hạn Refresh Token (ngày) |
| `CORS_ALLOWED_ORIGIN` | `http://localhost:3000` | Origin WebUI được phép gọi CORS & SignalR Credentials |
| `WEBUI_PORT` | `3000` | Cổng Frontend Next.js |
| `NEXT_PUBLIC_API_URL` | `http://localhost:5000/api` | URL gốc của Backend API cho WebUI |

---

## Tài Khoản Seed Mặc Định (`DatabaseSeeder.cs`)

Khi khởi động lần đầu, hệ thống tự động tạo đầy đủ phòng ban, chức vụ, ca làm việc, ngày lễ, loại phép và 9 tài khoản mẫu với mật khẩu như sau:

| Vai trò (`Role`) | Email | Mật khẩu | Hồ sơ / Phạm vi quyền hạn |
| :--- | :--- | :--- | :--- |
| **Admin** | `admin@attendance.com` | `Admin123!` | Toàn quyền hệ thống, Hangfire Dashboard, Audit Logs |
| **Director** | `director@attendance.com` | `Director123!` | Phê duyệt đơn nghỉ phép $>3$ ngày, Báo cáo, Audit Logs |
| **HR** | `hr@attendance.com` | `Hr123456!` | Quản trị nhân sự, phòng ban, chức vụ, ca trực, quỹ phép, xuất báo cáo |
| **Manager** | `manager.it@attendance.com` | `Manager123!` | Quản lý chấm công, duyệt đơn nghỉ phép ($\le 3$ ngày) & OT |
| **Employee** *(Dev)* | `dev.backend@attendance.com` | `Employee123!` | Check-in/Check-out, gửi đơn Leave/OT, xem lịch & bảng công cá nhân |
| **Employee** *(Dev)* | `dev.frontend@attendance.com` | `Employee123!` | Check-in/Check-out, gửi đơn Leave/OT, xem lịch & bảng công cá nhân |
| **Employee** *(Dev)* | `dev.fullstack@attendance.com` | `Employee123!` | Check-in/Check-out, gửi đơn Leave/OT, xem lịch & bảng công cá nhân |
| **Employee** *(QA)* | `qa.automation@attendance.com` | `Employee123!` | Check-in/Check-out, gửi đơn Leave/OT, xem lịch & bảng công cá nhân |
| **Employee** *(QA)* | `qa.manual@attendance.com` | `Employee123!` | Check-in/Check-out, gửi đơn Leave/OT, xem lịch & bảng công cá nhân |

---

## Tổng Quan Các Nhóm API Chính

- `/api/auth` — `login`, `register`, `admin/create-user`, `refresh-token`, `logout`, `change-password`, `me`
- `/api/employee` — CRUD nhân sự TPH (`developer`, `qa`, `manager`), phân trang, `promote`, `status`, `import-excel`
- `/api/departments` & `/api/positions` — Danh mục Phòng ban & Chức vụ (Cache-Aside Redis)
- `/api/workshifts` & `/api/holidays` — Ca làm việc, phân ca nhân viên & ngày nghỉ lễ
- `/api/attendance` — `check-in`, `check-out`, `my-history`, `employee/{id}`, danh sách phân trang
- `/api/leave` & `/api/overtime` — Quỹ phép, đăng ký & quy trình duyệt đa cấp (`approve`, `reject`, `cancel`)
- `/api/reports` — `dashboard`, `monthly-timesheet`, `export` (`xlsx`, `csv`, `pdf`)
- `/api/notifications` & `/api/audit-logs` — Thông báo cá nhân & nhật ký hệ thống `jsonb`

---

## Kiểm Thử & CI/CD

### Backend Tests
- **Unit Tests** (`119` test cases — NUnit, Moq, Shouldly):
  ```bash
  dotnet test tests/ManagerAttendance.Tests/ManagerAttendance.Tests.csproj
  ```
- **PostgreSQL Integration Tests** (`WebApplicationFactory<Program>` + `Testcontainers.PostgreSql` — yêu cầu Docker daemon đang chạy):
  ```bash
  dotnet test tests/ManagerAttendance.IntegrationTests/ManagerAttendance.IntegrationTests.csproj
  ```

### Frontend Quality Checks (`src/ManagerAttendance/WebUI`)
```bash
cd src/ManagerAttendance/WebUI
npm run lint
npm run typecheck
npm run build
```

### CI/CD Pipeline (`.github/workflows/ci.yml`)
Pipeline tự động chạy trên `push`/`pull_request` vào `main` với 3 job:
1. **`backend`**: Restore, build Release, chạy Unit Tests và PostgreSQL Integration Tests qua Testcontainers.
2. **`webui`**: `npm ci`, chạy ESLint (`npm run lint`), TypeScript (`npm run typecheck`) và build Next.js production bundle (`npm run build`).
3. **`docker`**: Build kiểm chứng cả 2 Docker images (`src/ManagerAttendance/Dockerfile` và `src/ManagerAttendance/WebUI/Dockerfile`).
