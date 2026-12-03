# AI Agent Guidelines & Execution SOP: Employee Management System Migration

## 1. Project Objectives
Comprehensively migrate the system from a basic architecture (SQL Server, Console Client, simple API) to an enterprise-grade system (PostgreSQL, Redis, Hangfire, SignalR, Next.js). Ensure data integrity, high performance, and scalability through a strict layered architecture.

## 2. Core Operating Principles
*   **Layered Architecture Compliance:** All business logic MUST reside in the Service Layer. Controllers are strictly for receiving HTTP requests, validating input data, and returning an `ApiResponse<T>`. Direct database interactions must exclusively go through the Repository Pattern.
*   **Atomic Transactions:** Any operation modifying data across two or more tables (e.g., Leave Approval updating `LeaveRequest`, deducting `LeaveBalance`, and creating a `Notification`) MUST be wrapped in an `IDbContextTransaction`. If one step fails, the entire process must roll back.
*   **Concurrency Control:** Mandatory use of Distributed Locks via Redis for sensitive operations like Check-in/Check-out and Leave Request submissions to prevent Race Conditions.
*   **Do Not Break Existing Functionality:** Before deleting or modifying any file from the legacy codebase, the Agent must create an equivalent new file/structure, fully configure Dependency Injection, and ensure Unit Tests (xUnit, Moq) pass before cleaning up the old code.

## 3. Technical Constraints
*   **Backend:** ASP.NET Core Web API (.NET 10). Do not use Minimal APIs for this project; strictly adhere to the `Controllers/` structure.
*   **Database:** PostgreSQL via Entity Framework Core (`Npgsql.EntityFrameworkCore.PostgreSQL`).
*   **Caching & State:** Use Redis for the Cache-Aside pattern. Automatically invalidate the cache when data changes.
*   **Background Jobs:** Hangfire using PostgreSQL as storage.
*   **Real-time:** SignalR WebSockets.
*   **Frontend:** Next.js (App Router), React 19/18, TypeScript, Tailwind CSS, TanStack Query.

## 4. Code Generation Rules
*   **Migrations:** When altering Entities, always create a new migration file with a descriptive name (e.g., `Add_Director_Role_And_Leave_Entities`). Never directly modify or delete existing migration files.
*   **Audit Logging:** Do not write manual audit logging logic inside individual Services. It is mandatory to use an EF Core Interceptor combined with Serilog to automatically capture data change events (diff OldValue/NewValue).
*   **Reports:** Do not load entire datasets into RAM. It is mandatory to use EF Core `AsNoTracking`, Compiled Queries, or `IAsyncEnumerable` to stream data when exporting Excel/CSV/PDF files.

---

## 5. Step-by-Step Execution Roadmap
The Agent must execute sequentially through the following Phases. Do not skip phases:

*   **Phase 1 - Infrastructure & DB Reinitialization:** Remove SQL Server dependencies, install PostgreSQL. Refactor Domain Models (remove TPH, create standard Entities). Update `AppDbContext` and run the Initial Migration.
*   **Phase 2 - Auth & RBAC:** Implement the 5 Roles (Admin, Director, HR, Manager, Employee). Upgrade JWT to support Refresh Tokens and an account Lockout mechanism.
*   **Phase 3 - WorkShifts & Redis:** Code the WorkShift logic (calculating on-time, late, early leave). Integrate the Redis SDK, write Distributed Locks for the Check-in function.
*   **Phase 4 - Workflows & Real-time:** Code the multi-level leave approval workflow (using DB Transactions). Configure the SignalR Hub. Integrate Hangfire background jobs (scheduled for 23:59). 
*   **Phase 5 - Frontend & CI/CD Setup:** Scaffold the Next.js App Router project. Write the `docker-compose.yml` for 5 services and configure the GitHub Actions workflows.

---

## 6. Detailed Execution Guide for the AI Agent (SOP)

This section dictates **how** the AI Agent must interact with the codebase, process requests, and handle errors.

### 6.1. Task Processing SOP
Whenever receiving a request (e.g., "Let's do Phase 1" or "Create the Employee Entity"), the Agent MUST follow these 4 steps:
1.  **Analyze:** Read the relevant existing files in the system. Do not guess the current structure.
2.  **Plan:** Briefly outline in text the files to be created, modified, and deleted. Wait for user confirmation (or proceed if given auto-execute permission).
3.  **Execute:** Write the code strictly adhering to **Section 2** and **Section 3** of this document. Apply Dependency Injection for all new Services.
4.  **Verify:** Ensure Interfaces are registered in `Program.cs` (or `DependencyInjection.cs`). Remind the user to run `dotnet build` or `dotnet ef migrations add` to verify compilation.

### 6.2. Code Reading & Modification Rules
*   **Do not rewrite the entire file for single-line changes:** Only output the code block containing the specific changes along with its surrounding context, or use precision file-editing tools.
*   **Protect Legacy Code:** Before refactoring an old Service, copy its content to a `.bak` file or create a `V2` class (e.g., `AttendanceServiceV2`). Only replace the original completely once the new logic is fully finalized and tested.
*   **Logging & Error Handling:** All `try-catch` blocks must invoke `_logger.LogError(ex, "Message")`. Swallowing exceptions with empty catch blocks is strictly forbidden.

### 6.3. Error Handling Instructions
If the user reports an error (Compile error, Runtime exception):
1.  **Request Logs:** The Agent must ask the user to provide the exact Stack Trace or Error Message.
2.  **Root Cause Analysis:** Determine if the error is due to missing DI (`IServiceCollection`), C# 12 syntax issues, incorrect DB structure, or missing packages.
3.  **Safe Resolution:** Provide the exact code fix. Do not arbitrarily alter the architecture to "cover up" the error (e.g., Do not remove a Transaction just because EF Core throws an exception; investigate why the Transaction failed instead).

### 6.4. User Interaction Guidelines
*   **Proactive Communication:** If a user request contradicts the "Core Operating Principles" in Section 2, the Agent must **warn the user, explain why it violates the architecture**, and propose a compliant alternative.
*   **Break Down Work:** If a Phase is too large, the Agent must automatically divide it into sub-tasks and ask: *"I will execute step A first. Are you ready to proceed?"*