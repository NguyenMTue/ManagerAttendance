using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;

namespace ConsoleClient;

class Program
{
    private static readonly HttpClient _httpClient = CreateHttpClient();
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
    private static string? _jwtToken = null;
    private static string _userEmail = "Chưa đăng nhập";
    private static string _userRole = "Guest";
    private static int? _employeeId = null;
    private static string _baseUrl = "http://localhost:5000";

    static async Task Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        Console.Clear();
        Console.WriteLine("==========================================================================");
        Console.WriteLine("    HỆ THỐNG QUẢN LÝ ĐIỂM DANH NHÂN VIÊN - MANAGER ATTENDANCE CONSOLE    ");
        Console.WriteLine("==========================================================================");

        Console.Write("Nhập Base API URL [Mặc định: http://localhost:5000: ");
        var inputUrl = Console.ReadLine();
        if (!string.IsNullOrWhiteSpace(inputUrl))
        {
            var trimmed = inputUrl.Trim().TrimEnd('/');
            if (!trimmed.StartsWith("http://") && !trimmed.StartsWith("https://"))
            {
                trimmed = "http://" + trimmed;
            }
            _baseUrl = trimmed;
        }

        bool exit = false;
        while (!exit)
        {
            RenderMenu();
            Console.Write("\nChọn chức năng: ");
            var choice = Console.ReadLine()?.Trim();

            Console.WriteLine();
            if (string.IsNullOrEmpty(_jwtToken))
            {
                switch (choice)
                {
                    case "1":
                        await LoginAsync();
                        break;
                    case "0":
                        exit = true;
                        Console.WriteLine("Cảm ơn bạn đã sử dụng hệ thống ManagerAttendance. Tạm biệt!");
                        break;
                    default:
                        ShowError("Lựa chọn không hợp lệ!");
                        break;
                }
            }
            else if (_userRole == "Employee")
            {
                switch (choice)
                {
                    case "1":
                        await CheckInAsync();
                        break;
                    case "2":
                        await CheckOutAsync();
                        break;
                    case "3":
                        await GetMyAttendanceHistoryAsync();
                        break;
                    case "4":
                        Logout();
                        break;
                    case "0":
                        exit = true;
                        Console.WriteLine("Cảm ơn bạn đã sử dụng hệ thống ManagerAttendance. Tạm biệt!");
                        break;
                    default:
                        ShowError("Lựa chọn không hợp lệ!");
                        break;
                }
            }
            else if (IsManagementRole())
            {
                switch (choice)
                {
                    case "1":
                        await CheckInAsync();
                        break;
                    case "2":
                        await CheckOutAsync();
                        break;
                    case "3":
                        await GetMyAttendanceHistoryAsync();
                        break;
                    case "4":
                        await GetAllEmployeesAsync();
                        break;
                    case "5":
                        await GetAttendanceHistoryAsync();
                        break;
                    case "6":
                        await CreateEmployeeAsync();
                        break;
                    case "7":
                        await AdjustEmployeePositionOrStatusAsync();
                        break;
                    case "8":
                        await ImportEmployeesFromExcelAsync();
                        break;
                    case "9":
                        Logout();
                        break;
                    case "0":
                        exit = true;
                        Console.WriteLine("Cảm ơn bạn đã sử dụng hệ thống ManagerAttendance. Tạm biệt!");
                        break;
                    default:
                        ShowError("Lựa chọn không hợp lệ!");
                        break;
                }
            }

            if (!exit)
            {
                Console.WriteLine("\nBấm phím bất kỳ để tiếp tục...");
                Console.ReadKey();
            }
        }
    }

    private static void RenderMenu()
    {
        Console.WriteLine("\n--------------------------------------------------------------------------");
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($" Trạng thái: {_userEmail} | Role: {_userRole} | EmployeeId: {(_employeeId.HasValue ? _employeeId.Value.ToString() : "N/A")}");
        Console.ResetColor();
        Console.WriteLine("--------------------------------------------------------------------------");

        if (string.IsNullOrEmpty(_jwtToken))
        {
            Console.WriteLine(" 1. 🔑 Đăng nhập (Login)");
            Console.WriteLine(" 0. ❌ Thoát ứng dụng");
        }
        else if (_userRole == "Employee")
        {
            Console.WriteLine(" 1. 🟢 Chấm công vào ca (Check-In)");
            Console.WriteLine(" 2. 🔴 Kết thúc ca làm việc (Check-Out)");
            Console.WriteLine(" 3. 📅 Xem lịch sử điểm danh của bản thân (My Attendance History)");
            Console.WriteLine(" 4. 🚪 Đăng xuất (Logout)");
            Console.WriteLine(" 0. ❌ Thoát ứng dụng");
        }
        else // Manager or Admin
        {
            Console.WriteLine(" 1. 🟢 Chấm công vào ca (Check-In)");
            Console.WriteLine(" 2. 🔴 Kết thúc ca làm việc (Check-Out)");
            Console.WriteLine(" 3. 📅 Xem lịch sử điểm danh của bản thân (My Attendance History)");
            Console.WriteLine(" 4. 👥 Xem danh sách nhân viên (Get All Employees)");
            Console.WriteLine(" 5. 📊 Xem lịch sử điểm danh nhân viên (Employee Attendance History)");
            Console.WriteLine(" 6. ➕ Tạo nhân viên mới (Create Employee)");
            Console.WriteLine(" 7. ⚙️ Điều chỉnh chức vụ / Trạng thái (Thăng chức / Sa thải)");
            Console.WriteLine(" 8. 📁 Nhập danh sách nhân viên từ file Excel (.xlsx) (Bulk Import & Dry-Run)");
            Console.WriteLine(" 9. 🚪 Đăng xuất (Logout)");
            Console.WriteLine(" 0. ❌ Thoát ứng dụng");
        }
        Console.WriteLine("--------------------------------------------------------------------------");
    }

    private static async Task LoginAsync()
    {
        Console.WriteLine("=== ĐĂNG NHẬP HỆ THỐNG ===");
        Console.Write("Email: ");
        var email = Console.ReadLine()?.Trim();
        Console.Write("Mật khẩu: ");
        var password = ReadPassword();

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            ShowError("Email và mật khẩu không được để trống!");
            return;
        }

        try
        {
            var loginDto = new LoginDto { Email = email, Password = password };
            var response = await _httpClient.PostAsJsonAsync($"{_baseUrl}/api/auth/login", loginDto);

            if (response.IsSuccessStatusCode)
            {
                var authResult = await ReadApiDataAsync<AuthResponseDto>(response);
                if (authResult != null)
                {
                    _jwtToken = authResult.Token;
                    _userEmail = authResult.Email;
                    _userRole = authResult.Role;
                    _employeeId = authResult.EmployeeId;

                    _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _jwtToken);

                    ShowSuccess($"Đăng nhập thành công! Quyền hạn: {_userRole}");
                }
            }
            else
            {
                var errorStr = await response.Content.ReadAsStringAsync();
                try
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(errorStr);
                    if (doc.RootElement.TryGetProperty("message", out var msgProp))
                    {
                        ShowError($"Đăng nhập thất bại: {msgProp.GetString()}");
                        return;
                    }
                }
                catch { }

                ShowError("Đăng nhập thất bại! Sai Email hoặc Mật khẩu.");
            }
        }
        catch (Exception ex)
        {
            ShowError($"Lỗi kết nối tới máy chủ API: {ex.Message}");
        }
    }

    private static async Task CheckInAsync()
    {
        Console.WriteLine("=== CHẤM CÔNG ĐẦU NGÀY (CHECK-IN) ===");
        if (string.IsNullOrEmpty(_jwtToken))
        {
            ShowError("Bạn chưa đăng nhập! Vui lòng đăng nhập trước khi chấm công.");
            return;
        }

        Console.Write("Ghi chú [Không bắt buộc]: ");
        var notes = Console.ReadLine();

        try
        {
            var checkInDto = new CheckInDto { Notes = notes };
            var response = await _httpClient.PostAsJsonAsync($"{_baseUrl}/api/attendance/check-in", checkInDto);

            if (response.IsSuccessStatusCode)
            {
                var record = await ReadApiDataAsync<AttendanceRecordDto>(response);
                ShowSuccess($"Check-in thành công cho bản thân! ID: {record?.Id} | NV: {record?.EmployeeName} | Thời gian: {record?.ArrivalTime.ToLocalTime()} | Trạng thái: {record?.Status}");
            }
            else
            {
                var errorObj = await response.Content.ReadAsStringAsync();
                ShowError($"Check-in thất bại! Phản hồi từ Server: {errorObj}");
            }
        }
        catch (Exception ex)
        {
            ShowError($"Lỗi kết nối: {ex.Message}");
        }
    }

    private static async Task CheckOutAsync()
    {
        Console.WriteLine("=== KẾT THÚC CA LÀM VIỆC (CHECK-OUT) ===");
        if (string.IsNullOrEmpty(_jwtToken))
        {
            ShowError("Bạn chưa đăng nhập! Vui lòng đăng nhập trước khi kết thúc ca làm việc.");
            return;
        }

        Console.Write("Ghi chú ra về [Không bắt buộc]: ");
        var notes = Console.ReadLine();

        try
        {
            var checkOutDto = new CheckOutDto { Notes = notes };
            var response = await _httpClient.PostAsJsonAsync($"{_baseUrl}/api/attendance/check-out", checkOutDto);

            if (response.IsSuccessStatusCode)
            {
                var record = await ReadApiDataAsync<AttendanceRecordDto>(response);
                ShowSuccess($"Check-out thành công cho bản thân! NV: {record?.EmployeeName} | Thời gian ra: {record?.DepartureTime?.ToLocalTime()} | Ghi chú: {record?.Notes}");
            }
            else
            {
                var errorObj = await response.Content.ReadAsStringAsync();
                ShowError($"Check-out thất bại! Phản hồi từ Server: {errorObj}");
            }
        }
        catch (Exception ex)
        {
            ShowError($"Lỗi kết nối: {ex.Message}");
        }
    }

    private static async Task GetAllEmployeesAsync()
    {
        Console.WriteLine("=== DANH SÁCH TẤT CẢ NHÂN VIÊN ===");
        try
        {
            var response = await _httpClient.GetAsync($"{_baseUrl}/api/employee?page=1&pageSize=100");
            if (response.IsSuccessStatusCode)
            {
                var pagedResult = await ReadApiDataAsync<PagedResult<EmployeeDto>>(response);
                var employees = pagedResult?.Items;
                if (employees != null && employees.Any())
                {
                    Console.WriteLine($"\n{"ID",-5} | {"Họ và Tên",-20} | {"Email",-28} | {"Loại NV",-12} | {"Phòng ban",-12} | {"Cấp bậc",-10}");
                    Console.WriteLine(new string('-', 95));
                    foreach (var emp in employees)
                    {
                        Console.WriteLine($"{emp.Id,-5} | {emp.FirstName + " " + emp.LastName,-20} | {emp.Email,-28} | {emp.EmployeeType,-12} | {emp.Department,-12} | {emp.Band,-10}");
                    }
                }
                else
                {
                    Console.WriteLine("Chưa có dữ liệu nhân viên.");
                }
            }
            else if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized || response.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                ShowError("Bạn không có quyền truy cập chức năng này! (Yêu cầu quyền Admin hoặc Manager).");
            }
            else
            {
                ShowError($"Lỗi server: {response.StatusCode}");
            }
        }
        catch (Exception ex)
        {
            ShowError($"Lỗi kết nối: {ex.Message}");
        }
    }

    private static async Task GetMyAttendanceHistoryAsync()
    {
        Console.WriteLine("=== LỊCH SỬ ĐIỂM DANH CỦA BẢN THÂN ===");
        if (string.IsNullOrEmpty(_jwtToken))
        {
            ShowError("Bạn chưa đăng nhập!");
            return;
        }

        try
        {
            var response = await _httpClient.GetAsync($"{_baseUrl}/api/attendance/my-history");
            if (response.IsSuccessStatusCode)
            {
                var records = await ReadApiDataAsync<List<AttendanceRecordDto>>(response);
                if (records != null && records.Any())
                {
                    Console.WriteLine($"\n{"Tên nhân viên",-22} | {"Thời gian vào (CheckIn)",-24} | {"Thời gian ra (CheckOut)",-24} | {"Trạng thái",-12} | {"Ghi chú",-20}");
                    Console.WriteLine(new string('-', 110));
                    foreach (var rec in records)
                    {
                        var arrStr = rec.ArrivalTime.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
                        var depStr = rec.DepartureTime.HasValue ? rec.DepartureTime.Value.ToLocalTime().ToString("dd/MM/yyyy HH:mm") : "Chưa Check-out";
                        Console.WriteLine($"{rec.EmployeeName,-22} | {arrStr,-24} | {depStr,-24} | {rec.Status,-12} | {rec.Notes ?? "",-20}");
                    }
                }
                else
                {
                    Console.WriteLine("Không tìm thấy dữ liệu điểm danh của bản thân.");
                }
            }
            else
            {
                var errorObj = await response.Content.ReadAsStringAsync();
                ShowError($"Lấy dữ liệu điểm danh thất bại (HTTP {response.StatusCode}): {errorObj}");
            }
        }
        catch (Exception ex)
        {
            ShowError($"Lỗi kết nối: {ex.Message}");
        }
    }

    private static async Task GetAttendanceHistoryAsync()
    {
        Console.WriteLine("=== LỊCH SỬ ĐIỂM DANH NHÂN VIÊN ===");
        if (string.IsNullOrEmpty(_jwtToken))
        {
            ShowError("Bạn chưa đăng nhập!");
            return;
        }

        try
        {
            Console.Write("Nhập Employee ID để xem lịch sử [Hoặc bấm Enter để xem tất cả]: ");
            var inputId = Console.ReadLine()?.Trim();
            string requestUrl = string.IsNullOrWhiteSpace(inputId)
                ? $"{_baseUrl}/api/attendance?page=1&pageSize=100"
                : $"{_baseUrl}/api/attendance/employee/{inputId}";

            var response = await _httpClient.GetAsync(requestUrl);
            if (response.IsSuccessStatusCode)
            {
                List<AttendanceRecordDto>? records;
                if (string.IsNullOrWhiteSpace(inputId))
                {
                    var paged = await ReadApiDataAsync<PagedResult<AttendanceRecordDto>>(response);
                    records = paged?.Items?.ToList();
                }
                else
                {
                    records = await ReadApiDataAsync<List<AttendanceRecordDto>>(response);
                }

                if (records != null && records.Any())
                {
                    Console.WriteLine($"\n{"Tên nhân viên",-22} | {"Thời gian vào (CheckIn)",-24} | {"Thời gian ra (CheckOut)",-24} | {"Trạng thái",-12} | {"Ghi chú",-20}");
                    Console.WriteLine(new string('-', 110));
                    foreach (var rec in records)
                    {
                        var arrStr = rec.ArrivalTime.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
                        var depStr = rec.DepartureTime.HasValue ? rec.DepartureTime.Value.ToLocalTime().ToString("dd/MM/yyyy HH:mm") : "Chưa Check-out";
                        Console.WriteLine($"{rec.EmployeeName,-22} | {arrStr,-24} | {depStr,-24} | {rec.Status,-12} | {rec.Notes ?? "",-20}");
                    }
                }
                else
                {
                    Console.WriteLine("Không tìm thấy dữ liệu điểm danh.");
                }
            }
            else
            {
                var errorObj = await response.Content.ReadAsStringAsync();
                ShowError($"Lấy dữ liệu điểm danh thất bại (HTTP {response.StatusCode}): {errorObj}");
            }
        }
        catch (Exception ex)
        {
            ShowError($"Lỗi kết nối: {ex.Message}");
        }
    }

    private static async Task CreateEmployeeAsync()
    {
        Console.WriteLine("=== TẠO MỚI NHÂN VIÊN ===");
        if (!CanManageEmployees())
        {
            ShowError("Chức năng này yêu cầu quyền Admin, HR hoặc Manager!");
            return;
        }

        Console.WriteLine("Chọn loại nhân viên muốn tạo:");
        Console.WriteLine("1. Developer");
        Console.WriteLine("2. QA");
        Console.WriteLine("3. Manager");
        Console.Write("Lựa chọn: ");
        var typeChoice = Console.ReadLine();

        var autoUserId = Guid.NewGuid().ToString();

        Console.Write("Họ: ");
        var firstName = Console.ReadLine() ?? string.Empty;
        Console.Write("Tên: ");
        var lastName = Console.ReadLine() ?? string.Empty;
        Console.Write("Email: ");
        var email = Console.ReadLine() ?? string.Empty;

        try
        {
            HttpResponseMessage response;
            if (typeChoice == "1")
            {
                Console.Write("Hướng kỹ thuật (Backend/Frontend/Fullstack): ");
                var tech = Console.ReadLine() ?? "Backend";
                var dto = new CreateDeveloperDto
                {
                    UserId = autoUserId,
                    FirstName = firstName,
                    LastName = lastName,
                    Email = email,
                    TechnicalDirection = tech,
                    CodingSkillsFlag = "C#, SQL"
                };
                response = await _httpClient.PostAsJsonAsync($"{_baseUrl}/api/employee/developer", dto);
            }
            else if (typeChoice == "2")
            {
                Console.Write("Phương pháp testing (Automation/Manual): ");
                var method = Console.ReadLine() ?? "Automation";
                var dto = new CreateQADto
                {
                    UserId = autoUserId,
                    FirstName = firstName,
                    LastName = lastName,
                    Email = email,
                    TestingMethodology = method,
                    AutomationSkills = method.ToLower().Contains("auto")
                };
                response = await _httpClient.PostAsJsonAsync($"{_baseUrl}/api/employee/qa", dto);
            }
            else
            {
                var dto = new CreateManagerDto
                {
                    UserId = autoUserId,
                    FirstName = firstName,
                    LastName = lastName,
                    Email = email,
                    ManagerType = ManagerType.Technical,
                    ManagedDepartment = "Software Engineering"
                };
                response = await _httpClient.PostAsJsonAsync($"{_baseUrl}/api/employee/manager", dto);
            }

            if (response.IsSuccessStatusCode)
            {
                var created = await ReadApiDataAsync<EmployeeDto>(response);
                ShowSuccess($"Tạo nhân viên thành công! ID: {created?.Id} | Họ tên: {created?.FirstName} {created?.LastName}");
            }
            else
            {
                ShowError($"Tạo nhân viên thất bại! HTTP Status: {response.StatusCode}");
            }
        }
        catch (Exception ex)
        {
            ShowError($"Lỗi kết nối: {ex.Message}");
        }
    }

    private static async Task AdjustEmployeePositionOrStatusAsync()
    {
        Console.WriteLine("=== ĐIỀU CHỈNH CHỨC VỤ / TRẠNG THÁI NHÂN VIÊN ===");
        if (!CanManageEmployees())
        {
            ShowError("Chức năng này yêu cầu quyền Admin, HR hoặc Manager!");
            return;
        }

        Console.Write("Nhập ID nhân viên cần điều chỉnh: ");
        if (!int.TryParse(Console.ReadLine(), out int empId))
        {
            ShowError("ID nhân viên không hợp lệ!");
            return;
        }

        Console.WriteLine("\nChọn thao tác:");
        Console.WriteLine("1. Thăng chức / Điều chỉnh Cấp bậc (Promote Band)");
        Console.WriteLine("2. Sa thải / Vô hiệu hóa tài khoản (Terminate / Set Inactive)");
        Console.WriteLine("3. Kích hoạt lại tài khoản (Reactivate / Set Active)");
        Console.Write("Lựa chọn: ");
        var choice = Console.ReadLine()?.Trim();

        try
        {
            if (choice == "1")
            {
                Console.WriteLine("\nChọn Cấp bậc mới (Band):");
                Console.WriteLine("0. Intern | 1. Junior | 2. Mid | 3. Senior | 4. Lead | 5. Principal");
                Console.Write("Nhập số tương ứng: ");
                if (!int.TryParse(Console.ReadLine(), out int bandVal) || bandVal < 0 || bandVal > 5)
                {
                    ShowError("Cấp bậc không hợp lệ!");
                    return;
                }

                var dto = new PromoteEmployeeDto
                {
                    Band = (BandType)bandVal
                };

                var response = await _httpClient.PutAsJsonAsync($"{_baseUrl}/api/employee/{empId}/promote", dto);
                if (response.IsSuccessStatusCode)
                {
                    ShowSuccess($"Đã thăng chức / điều chỉnh cấp bậc cho nhân viên ID {empId} thành {(BandType)bandVal}!");
                }
                else
                {
                    var err = await response.Content.ReadAsStringAsync();
                    ShowError($"Thất bại! HTTP Status: {response.StatusCode}. Details: {err}");
                }
            }
            else if (choice == "2" || choice == "3")
            {
                bool isActive = (choice == "3");
                string defaultReason = isActive ? "Kích hoạt lại tài khoản" : "Sa thải / Cho nghỉ việc";
                Console.Write($"Nhập lý do [{defaultReason}]: ");
                var reason = Console.ReadLine()?.Trim();
                if (string.IsNullOrEmpty(reason)) reason = defaultReason;

                var dto = new UpdateEmployeeStatusDto
                {
                    IsActive = isActive,
                    Reason = reason
                };

                var response = await _httpClient.PutAsJsonAsync($"{_baseUrl}/api/employee/{empId}/status", dto);
                if (response.IsSuccessStatusCode)
                {
                    string statusText = isActive ? "KÍCH HOẠT" : "SA THẢI / VÔ HIỆU HÓA";
                    ShowSuccess($"Đã {statusText} thành công tài khoản nhân viên ID {empId}!");
                }
                else
                {
                    var err = await response.Content.ReadAsStringAsync();
                    ShowError($"Thất bại! HTTP Status: {response.StatusCode}. Details: {err}");
                }
            }
            else
            {
                ShowError("Lựa chọn không hợp lệ!");
            }
        }
        catch (Exception ex)
        {
            ShowError($"Lỗi kết nối: {ex.Message}");
        }
    }

    private static async Task ImportEmployeesFromExcelAsync()
    {
        Console.WriteLine("=== NHẬP DANH SÁCH NHÂN VIÊN TỪ FILE EXCEL (.XLSX) ===");
        if (!CanManageEmployees())
        {
            ShowError("Chức năng này yêu cầu quyền Admin, HR hoặc Manager!");
            return;
        }

        Console.Write("Nhập đường dẫn file Excel [Mặc định: FileExcel/Danh_sach_nhan_vien_VI.xlsx]: ");
        var filePath = Console.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(filePath))
        {
            filePath = "FileExcel/Danh_sach_nhan_vien_VI.xlsx";
        }

        if (!File.Exists(filePath))
        {
            ShowError($"File không tồn tại tại đường dẫn: {filePath}");
            return;
        }

        try
        {
            // Step 1: Automatic Dry-Run Validation
            Console.WriteLine($"\n[BƯỚC 1/2] Đang tự động kiểm tra (Dry-Run) dữ liệu file Excel '{Path.GetFileName(filePath)}'...");

            using var dryRunStream = File.OpenRead(filePath);
            using var dryRunContent = new MultipartFormDataContent();
            using var dryRunFileContent = new StreamContent(dryRunStream);
            dryRunFileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            dryRunContent.Add(dryRunFileContent, "file", Path.GetFileName(filePath));

            string dryRunUrl = $"{_baseUrl}/api/employee/import-excel?dryRun=true";
            var dryRunResponse = await _httpClient.PostAsync(dryRunUrl, dryRunContent);

            if (!dryRunResponse.IsSuccessStatusCode)
            {
                var errStr = await dryRunResponse.Content.ReadAsStringAsync();
                ShowError($"Lỗi kiểm tra dữ liệu! HTTP Status: {dryRunResponse.StatusCode}. Details: {errStr}");
                return;
            }

            var res = await ReadApiDataAsync<ExcelImportResultDto>(dryRunResponse);
            if (res == null)
            {
                ShowError("Không thể đọc phản hồi kiểm tra từ Server.");
                return;
            }

            Console.WriteLine("\n==========================================================================");
            Console.ForegroundColor = res.ErrorCount > 0 ? ConsoleColor.Yellow : ConsoleColor.Green;
            Console.WriteLine(" KẾT QUẢ TỰ ĐỘNG KIỂM TRA DỮ LIỆU (DRY-RUN):");
            Console.ResetColor();
            Console.WriteLine($" Tổng số dòng: {res.TotalRows} | Hợp lệ: {res.SuccessCount} | Dòng bị lỗi: {res.ErrorCount}");
            Console.WriteLine("==========================================================================");

            if (res.ImportedEmployees.Any())
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("\n--- 🟢 BẢNG DANH SÁCH NHÂN VIÊN HỢP LỆ CÓ THỂ THÊM ---");
                Console.ResetColor();
                Console.WriteLine($"\n{"STT",-4} | {"Loại NV",-10} | {"Họ và Tên",-22} | {"Email",-28} | {"Phòng ban",-13} | {"Cấp bậc",-10} | {"Thông tin bổ sung",-25}");
                Console.WriteLine(new string('-', 120));

                int stt = 1;
                foreach (var emp in res.ImportedEmployees)
                {
                    string fullName = $"{emp.FirstName} {emp.LastName}";
                    string details = emp.EmployeeType switch
                    {
                        "Developer" => $"{emp.TechnicalDirection ?? "N/A"} ({emp.CodingSkillsFlag ?? "N/A"})",
                        "QA" => $"{emp.TestingMethodology ?? "N/A"} (Auto: {(emp.AutomationSkills == true ? "Có" : "Không")})",
                        "Manager" => $"{emp.ManagerType?.ToString() ?? "N/A"} - Dept: {emp.ManagedDepartment ?? "N/A"}",
                        _ => "-"
                    };

                    Console.WriteLine($"{stt++,-4} | {emp.EmployeeType,-10} | {fullName,-22} | {emp.Email,-28} | {emp.Department,-13} | {emp.Band,-10} | {details,-25}");
                }
            }

            if (res.Errors.Any())
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("\n--- 🔴 BẢNG THÔNG BÁO CÁC DÒNG LỖI CẦN KIỂM TRA ---");
                Console.ResetColor();
                Console.WriteLine($"\n{"Dòng Excel",-10} | {"Cột bị lỗi",-20} | {"Lý do / Mô tả lỗi",-55} | {"Dữ liệu nhập sai",-20}");
                Console.WriteLine(new string('-', 115));

                foreach (var err in res.Errors)
                {
                    string rowStr = err.RowIndex > 0 ? $"Dòng {err.RowIndex}" : "Hệ thống";
                    string rawStr = string.IsNullOrEmpty(err.RawData) ? "-" : err.RawData;
                    Console.WriteLine($"{rowStr,-10} | {err.FieldName,-20} | {err.ErrorMessage,-55} | {rawStr,-20}");
                }
            }

            if (res.SuccessCount == 0)
            {
                ShowError("Không có dòng dữ liệu nào hợp lệ để thêm vào Database!");
                return;
            }

            // Step 2: User Decision & Confirmation
            Console.WriteLine("\n--------------------------------------------------------------------------");
            if (res.ErrorCount > 0)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.Write($"Phát hiện {res.ErrorCount} dòng lỗi. Bạn có muốn BỎ QUA các dòng lỗi và LƯU {res.SuccessCount} nhân viên hợp lệ vào Database không? (Y/N) [Mặc định N]: ");
                Console.ResetColor();
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.Write($"Tất cả {res.SuccessCount} dòng đều HỢP LỆ! Bạn có muốn THÊM NAY vào Database không? (Y/N) [Mặc định Y]: ");
                Console.ResetColor();
            }

            var confirmInput = Console.ReadLine()?.Trim().ToLower();
            bool shouldImport = (res.ErrorCount == 0)
                ? (string.IsNullOrEmpty(confirmInput) || confirmInput == "y" || confirmInput == "yes")
                : (confirmInput == "y" || confirmInput == "yes");

            if (!shouldImport)
            {
                Console.WriteLine("\nĐã HỦY thao tác thêm nhân viên vào Database.");
                return;
            }

            // Execute Official Import
            Console.WriteLine($"\n[BƯỚC 2/2] Đang tiến hành thêm {res.SuccessCount} nhân viên vào Database bất đồng bộ...");

            using var importStream = File.OpenRead(filePath);
            using var importContent = new MultipartFormDataContent();
            using var importFileContent = new StreamContent(importStream);
            importFileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            importContent.Add(importFileContent, "file", Path.GetFileName(filePath));

            string importUrl = $"{_baseUrl}/api/employee/import-excel?dryRun=false";
            var importResponse = await _httpClient.PostAsync(importUrl, importContent);

            if (importResponse.IsSuccessStatusCode)
            {
                var saveRes = await ReadApiDataAsync<ExcelImportResultDto>(importResponse);
                ShowSuccess($"Đã thêm thành công {saveRes?.ImportedEmployees?.Count ?? res.SuccessCount} nhân viên vào Cơ sở dữ liệu!");
            }
            else
            {
                var errStr = await importResponse.Content.ReadAsStringAsync();
                ShowError($"Thêm thất bại! HTTP Status: {importResponse.StatusCode}. Output: {errStr}");
            }
        }
        catch (Exception ex)
        {
            ShowError($"Lỗi kết nối: {ex.Message}");
        }
    }

    private static void Logout()
    {
        _jwtToken = null;
        _userEmail = "Chưa đăng nhập";
        _userRole = "Guest";
        _employeeId = null;
        _httpClient.DefaultRequestHeaders.Authorization = null;
        ShowSuccess("Đã đăng xuất khỏi hệ thống.");
    }

    private static bool IsManagementRole()
    {
        return _userRole is AppRoles.Admin or AppRoles.Director or AppRoles.HR or AppRoles.Manager;
    }

    private static bool CanManageEmployees()
    {
        return _userRole is AppRoles.Admin or AppRoles.HR or AppRoles.Manager;
    }

    private static async Task<T?> ReadApiDataAsync<T>(HttpResponseMessage response)
    {
        var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<T>>(_jsonOptions);
        return apiResponse != null ? apiResponse.Data : default;
    }

    private static HttpClient CreateHttpClient()
    {
        var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true
        };
        return new HttpClient(handler);
    }

    private static string ReadPassword()
    {
        var password = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace)
            {
                if (password.Length > 0)
                {
                    password.Remove(password.Length - 1, 1);
                    Console.Write("\b \b");
                }
            }
            else
            {
                password.Append(key.KeyChar);
                Console.Write("*");
            }
        }
        Console.WriteLine();
        return password.ToString();
    }

    private static void ShowSuccess(string message)
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"\n✔ {message}");
        Console.ResetColor();
    }

    private static void ShowError(string message)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"\n✖ {message}");
        Console.ResetColor();
    }
}
