namespace ManagerAttendance.DTOs;

public class OfficeLocationDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Address { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public int AllowedRadiusMeters { get; set; }
    public string? AllowedIpCidrs { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateOfficeLocationDto
{
    public string Name { get; set; } = string.Empty;
    public string? Address { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public int AllowedRadiusMeters { get; set; } = 200;
    public string? AllowedIpCidrs { get; set; }
}

public class UpdateOfficeLocationDto
{
    public string Name { get; set; } = string.Empty;
    public string? Address { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public int AllowedRadiusMeters { get; set; } = 200;
    public string? AllowedIpCidrs { get; set; }
    public bool IsActive { get; set; } = true;
}
