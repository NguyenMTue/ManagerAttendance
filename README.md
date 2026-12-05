# ManagerAttendance — Hệ Thống Quản Lý Nhân Sự & Chấm Công Doanh Nghiệp (HRMS)

[![CI/CD Pipeline](https://github.com/NguyenMTue/ManagerAttendance/actions/workflows/ci.yml/badge.svg)](https://github.com/NguyenMTue/ManagerAttendance/actions/workflows/ci.yml)
[![.NET 10.0](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![PostgreSQL 16](https://img.shields.io/badge/PostgreSQL-16-4169E1?logo=postgresql&logoColor=white)](https://www.postgresql.org/)
[![Redis 7](https://img.shields.io/badge/Redis-7-DC382D?logo=redis&logoColor=white)](https://redis.io/)
[![Next.js 16.3.5](https://img.shields.io/badge/Next.js-16.3.5-000000?logo=nextdotjs)](https://nextjs.org/)
[![Tests](https://img.shields.io/badge/Tests-119_Unit_%2B_7_Integration-22C55E?logo=nunit)](https://nunit.org/)

**ManagerAttendance** là hệ thống Quản lý Nhân sự, Chấm công, Ca làm việc, Nghỉ phép/Tăng ca và Báo cáo doanh nghiệp (**HRMS**). Hệ thống được xây dựng theo kiến trúc Full-Stack hiện đại với **ASP.NET Core 10 Web API**, **PostgreSQL 16**, **Redis 7**, **Hangfire**, **SignalR**, **ConsoleClient** và **Next.js 16 WebUI**, đóng gói đồng bộ qua Docker Compose.

---

## Mục Lục

- [Kiến Trúc Hệ Thống](#kiến-trúc-hệ-thống)
- [Tính Năng Chính](#tính-năng-chính)
- [Phân Quyền Theo Vai Trò (RBAC)](#phân-quyền-theo-vai-trò-rbac)
- [Công Nghệ Sử Dụng](#công-nghệ-sử-dụng)
- [Cấu Trúc Dự Án](#cấu-trúc-dự-án)
- [Hướng Dẫn Cài Đặt & Chạy Dự Án](#hướng-dẫn-cài-đặt--chạy-dự-án)
- [Biến Môi Trường](#biến-môi-trường)
- [Tài Khoản & Dữ Liệu Mẫu](#tài-khoản--dữ-liệu-mẫu)
- [Tổng Quan API Endpoints](#tổng-quan-api-endpoints)
- [Kiểm Thử & CI/CD](#kiểm-thử--cicd)

---

## Kiến Trúc Hệ Thống

```mermaid
flowchart LR
    User["Người dùng / Trình duyệt"] --> WebUI["Next.js 16 WebUI (:3000)"]
    CLI["ConsoleClient (.NET CLI)"] -->|REST API + JWT Bearer| API["ASP.NET Core 10 API (:5000)"]
    WebUI -->|REST API + JWT Bearer| API
    WebUI <-->|WebSocket + access_token| SignalR["SignalR Hub (/hubs/notifications)"]
    SignalR -.-> API
    API <-->|EF Core 10 / Npgsql (UTC, TPH, jsonb)| Postgres[("PostgreSQL 16 (:5432)")]
    API <-->|Cache-Aside + Distributed Lock| Redis[("Redis 7 (:6379)")]
    API --> Hangfire["Hangfire Worker & Dashboard (/hangfire)"]
    Hangfire --> Postgres
    API -->|AuditSaveChangesInterceptor| Postgres
```

### Điểm Nhấn Kiến Trúc
- **Phân tầng rõ ràng (Layered Architecture)**: `Controllers` → `Services` → `Repositories` & `UnitOfWork`, phản hồi đồng nhất qua `ApiResponse<T>` và `PagedResult<T>`.
- **Validation & Exception Pipeline**: Tự động kiểm tra đầu vào qua `FluentValidationFilter`, xử lý lỗi tập trung qua `GlobalExceptionMiddleware` và ghi log cấu trúc với **Serilog** (Console + File xoay vòng theo ngày).
- **Kế thừa TPH & Chuẩn hóa Múi Giờ**: Lưu `DateTime` chuẩn **UTC** trong PostgreSQL, quy đổi nghiệp vụ theo múi giờ Việt Nam (`Asia/Ho_Chi_Minh`, `UTC+7`).
- **Tự động Migrate & Seed**: API tự áp dụng EF Core Migrations và khởi tạo dữ liệu mẫu idempotent khi khởi động.

---

## Tính Năng Chính

### 1. Xác Thực, Bảo Mật & Phân Quyền
- **JWT Bearer + Single-Use Refresh Token Rotation**: Cấp Access Token ngắn hạn kèm Refresh Token dùng một lần (`POST /api/auth/refresh-token`); tự động phát hiện tái sử dụng token đã thu hồi và vô hiệu hóa toàn bộ phiên đăng nhập của người dùng.
- **Chống Leo Thang Đặc Quyền & IDOR**: `POST /api/auth/register` luôn ép cứng vai trò `Employee`; chỉ `Admin`/`HR` mới được tạo tài khoản nội bộ qua `POST /api/auth/admin/create-user`; các API hồ sơ, chấm công và bảng công kiểm soát chặt quyền sở hữu.
- **Account Lockout & Rate Limiting**: Khóa tài khoản `15` phút sau `5` lần đăng nhập sai liên tiếp; áp dụng giới hạn tần suất `auth-strict` (`10` request / `60` giây theo IP) và `api-general` (`100` request / phút theo người dùng).
- **5 Vai Trò Hệ Thống**: `Admin`, `Director`, `HR`, `Manager`, `Employee`.

### 2. Tổ Chức & Quản Lý Nhân Sự
- **Master Data & Cache-Aside**: Quản lý Phòng ban (`Departments`), Chức vụ (`Positions` cấp `Level`), sơ đồ người quản lý trực tiếp (`DirectManagerId`) với cơ chế cache qua Redis.
- **Mô Hình Kế Thừa TPH (Table-Per-Hierarchy)**: Phân loại nhân sự `Developer`, `QA`, `Manager` trên cùng bảng dữ liệu với mã nhân viên (`EMP-xxxx`), trạng thái lao động (`Active`, `Probation`, `OnLeave`, `Terminated`), nâng bậc (`Promote`) và bật/tắt trạng thái làm việc.
- **Import Excel Hàng Loạt Có Dry-Run**: Đọc file `.xlsx` qua `ExcelDataReader`, hỗ trợ cả mẫu tiêu đề Tiếng Việt (`FileExcel/Danh_sach_nhan_vien_VI.xlsx`) và Tiếng Anh (`FileExcel/EmployeeList_EN.xlsx`), kiểm tra dữ liệu trước khi ghi trong **Database Transaction**.

### 3. Ca Làm Việc & Chấm Công Thông Minh
- **WorkShift & Lịch Trực Cá Nhân**: Hỗ trợ nhiều ca làm việc (`STD-OFFICE`, `MORNING-EARLY`, v.v.), cấu hình khung nghỉ trưa (`BreakStart`/`BreakEnd`), biên độ đi muộn (`GracePeriodMinutes`) và phân ca theo từng nhân viên (`EmployeeSchedules`).
- **Tính Công & Tăng Ca Chính Xác**: Quy đổi giờ làm theo `UTC+7` khi Check-in/Check-out, tự động tính `LateMinutes`, `EarlyLeaveMinutes`, giờ công ròng (`WorkingHours`) đã trừ nghỉ trưa và `OvertimeHours` thực tế.
- **Distributed Lock Chống Trùng Lặp**: Sử dụng **Redis Distributed Lock** (fallback sang `SemaphoreSlim` khi chạy không có Redis) để ngăn double Check-in / Check-out khi có nhiều request đồng thời.

### 4. Quy Trình Nghỉ Phép, Tăng Ca & Ngày Lễ
- **Phê Duyệt Nghỉ Phép Đa Cấp (`LeaveRequests`)**:
  - Đơn `≤ 3` ngày làm việc: `Manager` (hoặc cấp quản lý) phê duyệt trực tiếp.
  - Đơn `> 3` ngày làm việc: `Manager` duyệt chuyển cấp (`PendingExecutive`) → `Director` hoặc `Admin` phê duyệt cuối cùng.
  - Tự động loại trừ cuối tuần và ngày nghỉ lễ (`Holidays`); trừ quỹ phép (`LeaveBalances`) theo năm dương lịch trong **Transaction + `SELECT ... FOR UPDATE`** chống âm quỹ khi duyệt đồng thời.
- **Tăng Ca (`OvertimeRequests`) & Ngày Lễ (`Holidays`)**: Đăng ký/duyệt OT và quản lý ngày lễ định kỳ hằng năm.

### 5. Realtime, Background Jobs, Audit Logs & Xuất Báo Cáo
- **Thông Báo Realtime SignalR (`/hubs/notifications`)**: Đẩy thông báo tức thì khi Check-in hoặc khi đơn Nghỉ phép/Tăng ca được duyệt/từ chối, đồng bộ biểu tượng chuông và Toast trên WebUI.
- **Hangfire Background Jobs (`/hangfire` — chỉ `Admin`)**:
  - `23:59` hằng ngày (`Asia/Ho_Chi_Minh`): `daily-attendance-eod` tự động đánh dấu `Absent` cho nhân viên vắng không phép (loại trừ ngày nghỉ/ngày lễ) và cảnh báo quên Check-out (idempotent).
  - `02:00` hằng ngày (`Asia/Ho_Chi_Minh`): `cleanup-expired-refresh-tokens` dọn dẹp Refresh Token hết hạn hoặc đã thu hồi quá hạn.
- **Audit Log `jsonb`**: `AuditSaveChangesInterceptor` tự động lưu dấu vết tạo/sửa/xóa/duyệt kèm `OldValues`, `NewValues` dạng `jsonb` và địa chỉ IP người gọi.
- **Báo Cáo & Xuất File Streaming**: Dashboard KPI phân tách theo vai trò, Bảng công tháng và xuất trực tiếp **Excel (`.xlsx` — MiniExcel)**, **CSV** (chống Formula Injection) và **PDF (QuestPDF)**.

### 6. Giao Diện WebUI Hiện Đại
- Xây dựng trên **Next.js 16 App Router + Turbopack** với Sidebar thu gọn được trên Desktop, Drawer trên Mobile và bảo vệ route theo vai trò.
- Tích hợp **Axios Interceptor** tự động xoay vòng Access Token/Refresh Token khi hết hạn, **TanStack Query** quản lý cache/invalidations, **React Hook Form + Zod** kiểm tra biểu mẫu và **Recharts** trực quan hóa biểu đồ chấm công.

---

## Phân Quyền Theo Vai Trò (RBAC)

| Chức năng / Module | Admin | Director | HR | Manager | Employee |
| :--- | :---: | :---: | :---: | :---: | :---: |
| Check-in / Check-out, lịch sử cá nhân, hồ sơ & đổi mật khẩu | ✅ | ✅ | ✅ | ✅ | ✅ |
| Xem Danh mục Phòng ban, Chức vụ, Ca làm, Ngày lễ | ✅ | ✅ | ✅ | ✅ | ✅ |
| Gửi / Hủy đơn Nghỉ phép & Tăng ca (OT) cá nhân | ✅ | ✅ | ✅ | ✅ | ✅ |
| Xem danh sách nhân sự, chấm công, báo cáo & xuất file (`xlsx/csv/pdf`) | ✅ | ✅ | ✅ | ✅ | ❌ |
| Duyệt đơn Nghỉ phép (`≤ 3` ngày) & đơn Tăng ca (OT) | ✅ | ✅ | ✅ | ✅ | ❌ |
| Phê duyệt cuối đơn Nghỉ phép `> 3` ngày (`PendingExecutive`) | ✅ | ✅ | ❌ | ❌ | ❌ |
| Thêm / Sửa / Nâng bậc / Import Excel nhân sự & Phân ca | ✅ | ❌ | ✅ | ✅ | ❌ |
| Tạo tài khoản nội bộ (`create-user`), quản lý Ca làm, Ngày lễ, Quỹ phép | ✅ | ❌ | ✅ | ❌ | ❌ |
| Tạo / Sửa Phòng ban & Chức vụ | ✅ | ❌ | ✅ | ❌ | ❌ |
| Đánh giá vắng mặt thủ công (`evaluate-absences`) | ✅ | ❌ | ✅ | ❌ | ❌ |
| Xem Nhật ký Hệ thống (`Audit Logs`) | ✅ | ✅ | ❌ | ❌ | ❌ |
| Xóa bản ghi Nhân sự / Phòng ban / Chức vụ / Chấm công & Hangfire Dashboard | ✅ | ❌ | ❌ | ❌ | ❌ |

---

## Công Nghệ Sử Dụng

| Thành phần | Công nghệ / Thư viện |
| :--- | :--- |
| **Backend API** | .NET `10.0`, ASP.NET Core Web API, AutoMapper `16.1.1`, FluentValidation `12.1.1`, Serilog `9.0.0`, Swashbuckle Swagger `7.0.0` |
| **Database & ORM** | PostgreSQL `16`, EF Core `10.0.5`, `Npgsql.EntityFrameworkCore.PostgreSQL` `10.0.0`, ASP.NET Core Identity `10.0.5` |
| **Cache & Locking** | Redis `7`, `StackExchange.Redis` `2.11.0`, `Microsoft.Extensions.Caching.StackExchangeRedis` `10.0.5` |
| **Jobs & Realtime** | Hangfire `1.8.23` (`Hangfire.PostgreSql` `1.21.1`), ASP.NET Core SignalR |
| **Import / Export** | `ExcelDataReader` `3.7.0`, `MiniExcel` `1.38.0`, `QuestPDF` `2025.4.0` |
| **Frontend WebUI** | Next.js `16.3.5` (App Router + Turbopack + Standalone), React `19.3.0`, TypeScript `6.0.3`, Tailwind CSS `4.3.3`, TanStack Query `5.103.0`, React Hook Form `7.88.0`, Zod `4.6.5`, Recharts `3.10.1`, `@microsoft/signalr` `11.0.0`, Lucide React |
| **Testing & Quality** | NUnit `4.5.1`, Moq `4.20.72`, Shouldly `4.3.0`, `Microsoft.AspNetCore.Mvc.Testing` `10.0.5`, `Testcontainers.PostgreSql` `4.3.0`, ESLint `9.39.5` (`eslint-config-next`) |
| **Container & CI/CD** | Docker, Docker Compose, GitHub Actions (`.github/workflows/ci.yml`) |

---

## Cấu Trúc Dự Án

```text
ManagerAttendance/
├── .github/workflows/ci.yml              # CI/CD: backend tests, webui checks, docker builds
├── FileExcel/                            # Mẫu Excel import nhân sự (VI & EN)
├── src/ManagerAttendance/
│   ├── BackgroundJobs/                   # Hangfire jobs: daily-attendance-eod, token cleanup
│   ├── Common/                           # ApiResponse, PagedResult, Policies, TimeZoneHelper
│   ├── Configuration/                    # EF Core Fluent configs, AutoMapper, Hangfire filter
│   ├── ConsoleClient/                    # .NET Console Client kết nối API
│   ├── Controllers/                      # 12 REST API Controllers
│   ├── DTOs/                             # Request / Response DTOs
│   ├── Enums/                            # Trạng thái, Band, DepartmentType, RequestStatus...
│   ├── Hubs/                             # SignalR NotificationHub (/hubs/notifications)
│   ├── Interceptors/                     # AuditSaveChangesInterceptor (jsonb audit trail)
│   ├── Middlewares/                      # GlobalExceptionMiddleware
│   ├── Migrations/                       # EF Core PostgreSQL Migrations
│   ├── Models/                           # Domain Entities (TPH Employee, WorkShift, Leave...)
│   ├── Repositories/                     # GenericRepository, Specific Repos & UnitOfWork
│   ├── Services/                         # Business Logic Services, Redis Cache & Locks
│   ├── Validators/                       # FluentValidation rules
│   ├── WebUI/                            # Next.js 16 App Router Frontend
│   │   └── src/
│   │       ├── app/                      # 14+ trang chức năng & trang Login
│   │       ├── components/               # Layout (Sidebar, Topbar, NotificationDropdown) & UI
│   │       ├── hooks/                    # TanStack Query & SignalR hooks
│   │       ├── lib/                      # Axios interceptor & Auth storage helpers
│   │       ├── providers/                # AuthProvider, QueryProvider, ToastProvider
│   │       └── types/                    # TypeScript interfaces khớp DTO Backend
│   ├── DatabaseSeeder.cs                 # Seed vai trò, 9 tài khoản & master data mặc định
│   ├── Dockerfile                        # Multi-stage Dockerfile cho Backend API
│   └── Program.cs                        # DI, Auth, Rate Limiting, Swagger, Health, Hangfire
├── tests/
│   ├── ManagerAttendance.Tests/          # 119 Unit Tests (NUnit + Moq + Shouldly)
│   └── ManagerAttendance.IntegrationTests/ # 7 PostgreSQL Integration Tests (Testcontainers)
├── .env.example                          # Biến môi trường mẫu cho Docker Compose
├── Directory.Packages.props              # Central Package Management cho toàn solution
├── docker-compose.yml                    # Full-stack stack: Postgres + Redis + API + WebUI
├── docker-compose.dev.yml                # Hạ tầng dev: Postgres + Redis
├── global.json                           # Cố định .NET SDK 10.0.201+
└── ManagerAttendance.slnx                # Solution .NET
```

---

## Hướng Dẫn Cài Đặt & Chạy Dự Án

### Cách 1: Chạy Toàn Bộ Hệ Thống Bằng Docker Compose (Khuyên Dùng)

1. **Tạo file `.env` từ mẫu:**
   - **Linux / macOS (Bash):**
     ```bash
     cp .env.example .env
     ```
   - **Windows (PowerShell):**
     ```powershell
     Copy-Item .env.example .env
     ```

2. **Khởi chạy đồng bộ PostgreSQL, Redis, Backend API và Next.js WebUI:**
   ```bash
   docker compose up -d --build
   ```

3. **Kiểm tra trạng thái các container:**
   ```bash
   docker compose ps
   ```

**Các địa chỉ truy cập sau khi khởi động:**

| Dịch vụ | URL | Mô tả |
| :--- | :--- | :--- |
| **Frontend WebUI** | http://localhost:3000 | Giao diện quản trị & chấm công Next.js |
| **Backend Swagger UI** | http://localhost:5000 | Tài liệu API tương tác (OpenAPI v1 + JWT Authorize) |
| **Health Liveness** | http://localhost:5000/health | Kiểm tra trạng thái tiến trình API |
| **Health Readiness** | http://localhost:5000/health/ready | Kiểm tra kết nối thực tế PostgreSQL & Redis |
| **Hangfire Dashboard** | http://localhost:5000/hangfire | Theo dõi Background Jobs (chỉ `Admin`) |
| **SignalR Hub** | `ws://localhost:5000/hubs/notifications` | WebSocket nhận thông báo realtime |

---

### Cách 2: Chạy Local Development (Hạ Tầng Docker + Code Trên Máy)

**Yêu cầu tiên quyết:**
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (`10.0.201` trở lên theo `global.json`)
- [Node.js](https://nodejs.org/) `22+`
- Docker Desktop (để chạy PostgreSQL & Redis và bộ Integration Tests)

1. **Khởi chạy `PostgreSQL` và `Redis` cho môi trường dev:**
   ```bash
   docker compose -f docker-compose.dev.yml up -d
   ```

2. **Chạy Backend API** (tự động migrate PostgreSQL & seed dữ liệu ở lần chạy đầu):
   ```bash
   dotnet run --project src/ManagerAttendance/ManagerAttendance.csproj
   ```

3. **Mở terminal thứ hai để chạy Frontend WebUI:**
   ```bash
   cd src/ManagerAttendance/WebUI
   npm install
   npm run dev
   ```

4. *(Tùy chọn)* **Chạy Console Client:**
   ```bash
   dotnet run --project src/ManagerAttendance/ConsoleClient/ConsoleClient.csproj
   ```

---

## Biến Môi Trường

Tất cả biến cấu hình Docker Compose được khai báo tại [`.env.example`](.env.example):

| Biến | Mặc định (`.env.example`) | Mô tả |
| :--- | :--- | :--- |
| `POSTGRES_USER` | `postgres` | Tên đăng nhập PostgreSQL |
| `POSTGRES_PASSWORD` | `YourStrongPassword123!` | Mật khẩu PostgreSQL |
| `POSTGRES_DB` | `ManagerAttendanceDb` | Tên database PostgreSQL |
| `POSTGRES_PORT` | `5432` | Cổng PostgreSQL ánh xạ ra host |
| `REDIS_PORT` | `6379` | Cổng Redis ánh xạ ra host |
| `API_PORT` | `5000` | Cổng Backend Web API |
| `ASPNETCORE_ENVIRONMENT` | `Development` | Môi trường ASP.NET Core (`Development` / `Production`) |
| `JWT_SECRET` | `SuperSecretKeyForManagerAttendanceApp123!` | Khóa ký JWT (tối thiểu `32` bytes UTF-8) |
| `JWT_ISSUER` | `ManagerAttendanceAPI` | JWT Issuer hợp lệ |
| `JWT_AUDIENCE` | `ManagerAttendanceClients` | JWT Audience hợp lệ |
| `JWT_EXPIRY_MINUTES` | `15` | Thời hạn Access Token (phút) |
| `JWT_REFRESH_TOKEN_EXPIRY_DAYS` | `7` | Thời hạn Refresh Token (ngày) |
| `CORS_ALLOWED_ORIGIN` | `http://localhost:3000` | Origin WebUI được phép gọi CORS & SignalR Credentials |
| `WEBUI_PORT` | `3000` | Cổng Frontend Next.js |
| `NEXT_PUBLIC_API_URL` | `http://localhost:5000/api` | URL gốc Backend API dùng khi build/chạy WebUI |

> **Lưu ý khi triển khai Production:** Bắt buộc thay đổi `JWT_SECRET` (ngẫu nhiên, tối thiểu 32 bytes) và `POSTGRES_PASSWORD`, đặt `ASPNETCORE_ENVIRONMENT=Production`, và cập nhật `CORS_ALLOWED_ORIGIN` + `NEXT_PUBLIC_API_URL` đúng theo tên miền thực tế.

---

## Tài Khoản & Dữ Liệu Mẫu

Khi khởi chạy lần đầu, [`DatabaseSeeder.cs`](src/ManagerAttendance/DatabaseSeeder.cs) tự động khởi tạo **5 vai trò**, **9 tài khoản mẫu** và dữ liệu danh mục nền tảng:

### Tài Khoản Đăng Nhập Mẫu

| Vai trò (`Role`) | Email | Mật khẩu | Hồ sơ / Phạm vi quyền hạn |
| :--- | :--- | :--- | :--- |
| **Admin** | `admin@attendance.com` | `Admin123!` | Toàn quyền hệ thống, Hangfire Dashboard, Audit Logs |
| **Director** | `director@attendance.com` | `Director123!` | Phê duyệt cuối đơn nghỉ phép `> 3` ngày, Báo cáo, Audit Logs |
| **HR** | `hr@attendance.com` | `Hr123456!` | Quản trị nhân sự, phòng ban, chức vụ, ca trực, quỹ phép, xuất báo cáo |
| **Manager** | `manager.it@attendance.com` | `Manager123!` | Quản lý đội ngũ IT, duyệt đơn nghỉ phép (`≤ 3` ngày) & OT |
| **Employee** *(Dev)* | `dev.backend@attendance.com` | `Employee123!` | Check-in/Check-out, gửi đơn Leave/OT, xem lịch & bảng công cá nhân |
| **Employee** *(Dev)* | `dev.frontend@attendance.com` | `Employee123!` | Check-in/Check-out, gửi đơn Leave/OT, xem lịch & bảng công cá nhân |
| **Employee** *(Dev)* | `dev.fullstack@attendance.com` | `Employee123!` | Check-in/Check-out, gửi đơn Leave/OT, xem lịch & bảng công cá nhân |
| **Employee** *(QA)* | `qa.automation@attendance.com` | `Employee123!` | Check-in/Check-out, gửi đơn Leave/OT, xem lịch & bảng công cá nhân |
| **Employee** *(QA)* | `qa.manual@attendance.com` | `Employee123!` | Check-in/Check-out, gửi đơn Leave/OT, xem lịch & bảng công cá nhân |

### Dữ Liệu Danh Mục Khởi Tạo Tự Động
- **5 Phòng ban**: `IT`, `DEV`, `QA`, `HR`, `MGMT`.
- **7 Chức vụ**: `JR` (Level 1), `MID` (2), `SR` (3), `LEAD` (4), `PRIN` (5), `MGR` (6), `DIR` (7).
- **2 Ca làm việc**: `STD-OFFICE` (`08:30–17:30`, nghỉ trưa `12:00–13:00`, grace `15` phút — mặc định) và `MORNING-EARLY` (`08:00–17:00`).
- **3 Loại nghỉ phép**: `ANNUAL` (`12` ngày/năm), `SICK` (`30` ngày/năm), `UNPAID` (không trừ quỹ) kèm quỹ phép năm hiện tại cho từng nhân viên.
- **4 Ngày nghỉ lễ Việt Nam định kỳ**: `01/01`, `30/04`, `01/05`, `02/09`.

---

## Tổng Quan API Endpoints

Tài liệu OpenAPI tương tác đầy đủ có sẵn tại Swagger UI (`http://localhost:5000`).

| Nhóm API | Base Route | Các Endpoint Chính |
| :--- | :--- | :--- |
| **Xác thực & Tài khoản** | `/api/auth` | `POST /login`, `POST /register`, `POST /admin/create-user`, `POST /refresh-token`, `POST /logout`, `POST /change-password`, `GET /me` |
| **Nhân sự (TPH)** | `/api/employee` | `GET /`, `GET /{id}`, `POST /developer`, `POST /qa`, `POST /manager`, `PUT /{id}`, `PUT /{id}/promote`, `PUT /{id}/status`, `DELETE /{id}`, `POST /import-excel` |
| **Phòng ban** | `/api/departments` | `GET /`, `GET /{id}`, `POST /`, `PUT /{id}`, `DELETE /{id}` |
| **Chức vụ** | `/api/positions` | `GET /`, `GET /{id}`, `POST /`, `PUT /{id}`, `DELETE /{id}` |
| **Ca làm & Lịch trực** | `/api/workshifts` | `GET /`, `GET /{id}`, `POST /`, `PUT /{id}`, `DELETE /{id}`, `GET /schedules/employee/{employeeId}`, `POST /schedules`, `DELETE /schedules/{scheduleId}` |
| **Ngày nghỉ lễ** | `/api/holidays` | `GET /`, `GET /{id}`, `POST /`, `PUT /{id}`, `DELETE /{id}` |
| **Chấm công** | `/api/attendance` | `GET /`, `GET /my-history`, `GET /employee/{employeeId}`, `POST /check-in`, `POST /check-out`, `POST /evaluate-absences`, `DELETE /{id}` |
| **Nghỉ phép** | `/api/leave` | `GET/POST /types`, `GET /my-balances`, `GET /balances/{employeeId}`, `PUT /balances`, `GET /requests`, `GET /my-requests`, `GET /requests/{id}`, `POST /requests`, `PUT /requests/{id}/approve`, `reject`, `cancel` |
| **Tăng ca (OT)** | `/api/overtime` | `GET /`, `GET /my-requests`, `GET /{id}`, `POST /`, `PUT /{id}/approve`, `reject`, `cancel` |
| **Báo cáo & Xuất file** | `/api/reports` | `GET /dashboard`, `GET /monthly-timesheet`, `GET /export/excel`, `GET /export/csv`, `GET /export/pdf` |
| **Thông báo** | `/api/notifications` | `GET /my`, `GET /unread-count`, `PUT /{id}/read`, `PUT /read-all` |
| **Audit Logs** | `/api/audit-logs` | `GET /` (Lọc nhật ký `jsonb` — `Admin`/`Director`) |
| **Vận hành & Realtime** | `/` | `GET /health`, `GET /health/ready`, `/hangfire`, `ws /hubs/notifications` |

---

## Kiểm Thử & CI/CD

### Backend Tests
- **Unit Tests** (`119` test cases — NUnit, Moq, Shouldly):
  ```bash
  dotnet test tests/ManagerAttendance.Tests/ManagerAttendance.Tests.csproj
  ```
- **PostgreSQL Integration Tests** (`7` test cases — `WebApplicationFactory<Program>` + `Testcontainers.PostgreSql`, yêu cầu Docker daemon đang chạy):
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

### CI/CD Pipeline ([`.github/workflows/ci.yml`](.github/workflows/ci.yml))
Pipeline tự động kích hoạt khi `push` hoặc mở `pull_request` vào nhánh `main` gồm 3 job:
1. **`backend`**: Restore, build cấu hình `Release`, chạy toàn bộ `119` Unit Tests và `7` PostgreSQL Integration Tests qua Testcontainers.
2. **`webui`**: `npm ci`, kiểm tra ESLint (`npm run lint`), TypeScript (`npm run typecheck`) và build production Next.js (`npm run build`).
3. **`docker`**: Phụ thuộc `backend` và `webui`; build kiểm chứng đồng thời cả 2 Docker images (`src/ManagerAttendance/Dockerfile` và `src/ManagerAttendance/WebUI/Dockerfile`).
