# Employee Management & Attendance System (HRMS)

> Enterprise-grade Human Resources & Attendance Management System

## 1. Project Overview

**Employee Management & Attendance System** is an enterprise-level software solution designed for centralized human resource management, work shift tracking, automated attendance calculation, workflow approvals (leave/overtime), and real-time reporting analytics.

The system is built to handle complex business logic, ensure data consistency during concurrent operations (concurrency), provide high scalability, and deliver an instant user experience through real-time notifications.

### 1.1. Core Features

*   **Organizational Management:** Manage employees, departments, positions, role allocations, and direct reporting lines (managers).
*   **Scheduling & Shift Engine:** Flexible shift configurations, including time frames, break times, and late-arrival tolerances (grace periods).
*   **Smart Attendance Tracking:** Automated Check-in/Check-out evaluating statuses (On Time, Late, Early Leave, Absent), aggregating working hours, and calculating overtime.
*   **Workflow Approvals:** Multi-level approval workflows for leave requests and overtime (OT) with real-time notifications.
*   **Reporting & Monitoring:** Intuitive statistical dashboards, performance analysis reports, and data export capabilities (Excel, CSV, PDF).
*   **System Administration & Security:** Role-Based Access Control (RBAC) and comprehensive system auditing (Audit Trail / Audit Log).

### 1.2. System Architecture Diagram

```text
                    ┌───────────────────────────┐
                    │          Next.js          │
                    │   (React + TypeScript)    │
                    └─────────────┬─────────────┘
                                  │
                              REST API
                                  │
                    ┌─────────────▼─────────────┐
                    │       ASP.NET Core        │
                    │          Web API          │
                    └─────────────┬─────────────┘
                                  │
         ┌────────────────────────┼────────────────────────┐
         │                        │                        │
         ▼                        ▼                        ▼
    PostgreSQL                  Redis                   Hangfire
         │                   (Distributed                  │
         │                  Cache & Lock)                  ▼
         │                                          Background Jobs
         │
         └────────────────────────┐
                                  ▼
                               SignalR
                                  │
                                  ▼
                         Realtime Notification
```

## 2. Key Skill Sets Demonstrated

The system is designed to cover and demonstrate 5 critical technical skill groups:

| Category | Technologies & Techniques Applied |
| :--- | :--- |
| **Backend** | C#, .NET 10, ASP.NET Core Web API, EF Core, LINQ, Dependency Injection, Repository & Service Layer Pattern, Middleware, JWT & Refresh Token, RBAC, FluentValidation, Serilog |
| **Database** | PostgreSQL, Normalized Relational Design (1-N, N-N), B-Tree & Composite Indexes, Database Transactions (Isolation levels), Views, Triggers, Stored Procedures, Query Optimization |
| **Frontend** | Next.js (App Router), React, TypeScript, Tailwind CSS, TanStack Query (React Query), Recharts / Chart.js |
| **Advanced Backend** | Redis (Cache Aside Pattern, Distributed Lock, Invalidation), Hangfire (Recurring Jobs, Scheduled Tasks), SignalR (WebSockets Realtime Hubs) |
| **DevOps & QA** | Git, Docker, Multi-stage Dockerfile, Docker Compose, Nginx Reverse Proxy, GitHub Actions (CI/CD Pipeline), Unit Testing (xUnit, Moq, FluentAssertions) |

## 3. Actors & Role-Based Access Control (RBAC)

```text
                               [ SYSTEM ]
                                   │
               ┌───────────┬───────┴───────┬───────────┐
               │           │               │           │
            [Admin]    [Director]        [HR]      [Manager]
                                                       │
                                                       │
                                                  [Employee]
```

### 3.1. Responsibility Matrix

1.  **Admin (System Administrator):**
    *   Full control over user accounts, Roles, and the Permissions matrix.
    *   Configures system parameters and monitors the global Audit Log.

2.  **Director (Executive Management):**
    *   **Executive Dashboard:** Views real-time macro reports (company-wide attendance rates, late/early leave trends, workforce turnover, overtime costs).
    *   **High-level Approvals:** Final approver for special leave requests (long-term leaves beyond Manager/HR authority) or mass overtime requests exceeding project budgets.
    *   **Organizational Monitoring:** Accesses all departments, positions, and structural data without dealing with daily HR data entry.
    *   **Audit & Compliance:** Reviews critical data changes (Audit Logs) to ensure transparency across HR and operational departments.

3.  **HR (Human Resources Specialist):**
    *   Manages employee profiles (lifecycle from onboarding to termination/account locking).
    *   Manages departments, positions, work shifts, company-wide schedules, and holidays.
    *   Monitors overall attendance data and approves enterprise-level reports.

4.  **Manager (Department Head):**
    *   Monitors team members directly under their assigned department.
    *   Approves leave requests and overtime (OT) submissions for subordinates.
    *   Tracks real-time team attendance and working statuses.

5.  **Employee (Standard User):**
    *   Views and updates personal profiles.
    *   Performs Check-in / Check-out for daily shifts.
    *   Checks work schedules, attendance history, and available leave balances.
    *   Submits leave requests, overtime proposals, and receives instant notifications.

## 4. Modules Breakdown

### 4.1. Authentication & Security
*   **Authentication Mechanism:** Access Token (JWT - short-lived) & Refresh Token (stored in DB/Redis - long-lived, with revoke mechanism).
*   **Features:** Login, Logout, Refresh Token, Forgot/Reset Password, Change Password, Account Lockout (after multiple failed attempts).

### 4.2. Employee, Department & Position Management
*   **Employee Profile (`Employee`):** Employee Code, Full Name, Gender, Date of Birth, ID/Phone/Email, Address, Avatar, Department, Position, Direct Manager (`ManagerId`), Hire Date, Employment Type, Status (Active/Probation/Terminated).
*   **Department (`Department`):** Code, Name, Description, Unit Head (Manager), Status.
*   **Position (`Position`):** Code, Name, Level, Job Description.

### 4.3. Work Schedule & Shift Engine
*   **Shift Specifications (`WorkShift`):**
    *   `StartTime`, `EndTime` (e.g., `08:00` - `17:00`).
    *   `BreakStart`, `BreakEnd` (e.g., `12:00` - `13:00`).
    *   `GracePeriod`: Allowed late arrival time (e.g., 15 minutes from `StartTime`).
*   **Attendance Status Algorithm:**
    *   Check-in $\le$ `StartTime + GracePeriod` $\rightarrow$ `ON_TIME`.
    *   Check-in $>$ `StartTime + GracePeriod` $\rightarrow$ `LATE` (calculates late minutes).
    *   Check-out $<$ `EndTime` $\rightarrow$ `EARLY_LEAVE` (calculates early minutes).
    *   No record logged during the day $\rightarrow$ `ABSENT` (unless an approved leave or holiday exists).

### 4.4. Leave & Overtime Workflow Management
*   **Leave Management (Balances & Requests):**
    *   Leave Types: Annual Leave, Sick Leave, Unpaid Leave.
    *   Balance Control: Tracks entitled days, used days, and remaining days.
    *   Ensures safe quota deduction using **Database Transactions** and **Locking** when multiple leave requests occur simultaneously.
*   **Overtime Management:**
    *   Registers outside-of-shift working hours.
    *   Automatically calculates actual OT hours after Manager approval and actual employee Check-out.

### 4.5. Holiday Management
*   Manages public holidays based on local laws or company policies.
*   Automated algorithm to exempt employees from `ABSENT` status on designated holidays.

### 4.6. Notification System (SignalR)
*   Real-time notification channel integrated with WebSockets via SignalR Hub.
*   Auto-triggered on: Leave/OT approval or rejection, abnormal shift alerts, security warnings.

### 4.7. Audit Log & System Tracking
*   Records details of sensitive operations: `UserId`, `Action` (Create/Update/Delete/Approve), `Entity`, `EntityId`, `OldValue` (JSON), `NewValue` (JSON), `IPAddress`, `Timestamp`.
*   Combines EF Core Interceptors with Serilog Structured Logging.

### 4.8. Dashboard & Advanced Reports
*   **Dashboard:** Distinct analytical interfaces for 4 roles (Admin, Director, HR, Manager, Employee) with highly interactive Recharts.
    *   *Includes Executive Dashboard for Directors showing macro trends and pending high-level approvals.*
*   **Aggregated Reports:** Optimized queries for monthly and departmental data summaries; exports directly to Excel, CSV, or PDF.

## 5. Database Schema Details

### 5.1. Main Entities
*   **Identity & RBAC:** `Users`, `Roles`, `Permissions`, `UserRoles`, `RolePermissions`, `RefreshTokens`.
*   **Organization & HR:** `Employees`, `Departments`, `Positions`.
*   **Scheduling & Attendance:** `WorkShifts`, `EmployeeSchedules`, `Attendances`.
*   **Requests & Holidays:** `LeaveTypes`, `LeaveBalances`, `LeaveRequests`, `OvertimeRequests`, `Holidays`.
*   **System:** `Notifications`, `AuditLogs`, `SystemSettings`.

### 5.2. Logical ERD Diagram

```text
[Users] ──(1:1)── [Employees] ──(N:1)── [Departments]
  │                     │                     │
  ├──< [UserRoles]      ├──< [Attendances]    └──< [Employees] (Manager)
  │                     ├──< [LeaveRequests]
  └──< [RefreshTokens]  ├──< [LeaveBalances]
                        ├──< [OvertimeRequests]
                        └──< [EmployeeSchedules] ──(N:1)── [WorkShifts]
```

## 6. Project Directory Structures

### 6.1. Backend (`ASP.NET Core Web API`)

```text
EmployeeManagement.Api/
├── Common/
│   ├── Constants/
│   ├── Extensions/
│   ├── Helpers/
│   └── Responses/              # Standardized ApiResponse<T>
├── Configuration/
│   ├── DatabaseConfiguration.cs
│   ├── JwtConfiguration.cs
│   ├── RedisConfiguration.cs
│   ├── HangfireConfiguration.cs
│   └── SwaggerConfiguration.cs
├── Controllers/
│   ├── AuthController.cs
│   ├── EmployeesController.cs
│   ├── DepartmentsController.cs
│   ├── PositionsController.cs
│   ├── AttendanceController.cs
│   ├── LeaveController.cs
│   ├── OvertimeController.cs
│   ├── ReportsController.cs
│   └── NotificationsController.cs
├── DTOs/
│   ├── Auth/
│   ├── Employee/
│   ├── Attendance/
│   ├── Leave/
│   ├── Overtime/
│   └── Report/
├── Enums/
├── Middlewares/                 # GlobalExceptionHandler, RequestLoggingMiddleware
├── Models/                      # Entity Models
├── Repositories/
│   ├── Interfaces/
│   └── Implementations/
├── Services/
│   ├── Interfaces/
│   └── Implementations/
├── Data/
│   ├── AppDbContext.cs
│   └── Migrations/
├── BackgroundJobs/              # AttendanceRecurringJobs, TokenCleanupJob
├── Hubs/                        # NotificationHub (SignalR)
├── Program.cs
└── appsettings.json
```

### 6.2. Frontend (`Next.js App Router`)

```text
employee-management-web/
├── app/
│   ├── (auth)/
│   │   ├── login/
│   │   ├── forgot-password/
│   │   └── reset-password/
│   ├── (dashboard)/
│   │   ├── dashboard/
│   │   ├── employees/
│   │   ├── departments/
│   │   ├── attendance/
│   │   ├── leave/
│   │   ├── overtime/
│   │   ├── reports/
│   │   └── settings/
│   └── layout.tsx
├── components/
│   ├── ui/                      # Data-table, Dialog, Button, Form Inputs
│   ├── employees/
│   ├── attendance/
│   ├── dashboard/
│   └── layout/                  # Sidebar, Header, NotificationDropdown
├── services/
│   ├── auth.service.ts
│   ├── employee.service.ts
│   ├── attendance.service.ts
│   └── leave.service.ts
├── hooks/                       # useAuth, useSignalR, useAttendance
├── types/                       # Interface & Type Definitions
├── utils/                       # Formatters, Date helpers
└── lib/                         # Axios client instance, TanStack Query client
```

## 7. Critical Core Flows

### Flow 1: Authentication & Authorization
$$
\text{User Login} \xrightarrow{\text{POST Credentials}} \text{Validate} \xrightarrow{\text{OK}} \text{Generate Access JWT + Refresh Token} \xrightarrow{\text{Return}} \text{Load Client RBAC}
$$

### Flow 2: Real-time Check-in Attendance

```text
[Employee Client]
       │
       ▼ (Check-in Request)
[API Controller] ─── Validate shift & duplicate check
       │
       ▼ Calculate Status (On-Time / Late)
[PostgreSQL] (Save Attendance Record)
       │
       ▼ Invalidate Attendance Cache
[Redis Cache]
       │
       ▼ Push Event: "Employee Checked In"
[SignalR Hub] ───────► [Manager Dashboard - Updates instantly]
```

### Flow 3: Leave Request Multi-Level Approval (Atomic Transaction)

1.  **Employee** submits a `LeaveRequest` (Initial status: `PENDING`).
2.  **Manager** performs `Approve` (If leave $\le 3$ days, proceeds to step 4. If $> 3$ days, status becomes `PENDING_EXECUTIVE`).
3.  **Director** performs final `Approve` for long-term requests.
4.  The system opens a **PostgreSQL Transaction** including:
    *   Change `LeaveRequest` status $\rightarrow$ `APPROVED`.
    *   Deduct corresponding days from `LeaveBalances` ($\text{Remaining} = \text{Remaining} - \text{RequestedDays}$).
    *   Create a new notification record in the `Notifications` table.
5.  After successful `Commit Transaction`: Triggers a real-time SignalR event to the Employee.

### Flow 4: End-of-Day Automated Processing (Hangfire Recurring Job)
*   **Trigger:** Scheduled to run daily at `23:59:00`.
*   **Process:**
    *   Scans for employees with shift schedules but missing Check-out records $\rightarrow$ Automatically assigns statuses or triggers warnings.
    *   Scans for employees without Check-ins and without approved leave/holidays $\rightarrow$ Logs an `ABSENT` record.
    *   Cleans up expired Refresh Tokens in the database.

### Flow 5: Aggregated Reporting Pipeline
*   Queries attendance and timesheet data using optimized Stored Procedures or EF Core Compiled Queries.
*   Aggregates attendance rates, total working hours, and OT hours by department.
*   Uses a streaming library to output binary files (`.xlsx`, `.pdf`) directly to the client for download, preventing high RAM consumption on the server.

## 8. Implementation Roadmap

*   [x] **Phase 1 - Architecture & Database Design:** Design the Database schema, establish Backend & Frontend folder structures.
*   [ ] **Phase 2 - Authentication & Master Data:** Build JWT/Refresh Token Auth module, CRUD for Employee, Department, and Position.
*   [ ] **Phase 3 - Attendance & Schedule Engine:** Build shift modules, attendance calculation algorithms, and integrate Redis Caching.
*   [ ] **Phase 4 - Workflow, SignalR & Hangfire:** Implement leave/OT approval workflows with Transactions, configure real-time sockets, and automate background jobs.
*   [ ] **Phase 5 - Dashboard, Reporting & DevOps:** Complete Recharts integrations, reporting exports, Docker Compose packaging, and setup GitHub Actions CI/CD.