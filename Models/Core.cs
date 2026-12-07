using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace UsedMedicalDevicesMarketplace.Models;

// ERD tables: roles, user_roles, users, governorates, cities, shipping_fees, system_settings.
// SQL Server types kept exactly as the ERD (int, nvarchar, decimal, datetime2, bit).

[Table("roles")]
public class Role
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Required, MaxLength(100)]
    [Column("name", TypeName = "nvarchar(100)")]
    public string Name { get; set; } = string.Empty;

    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
}

[Table("user_roles")]
public class UserRole
{
    [Column("user_id")]
    public int UserId { get; set; }
    public User? User { get; set; }

    [Column("role_id")]
    public int RoleId { get; set; }
    public Role? Role { get; set; }
}

[Table("users")]
public class User
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Required, MaxLength(100)]
    [Column("full_name", TypeName = "nvarchar(100)")]
    public string FullName { get; set; } = string.Empty;

    [Required, MaxLength(256)]
    [Column("email", TypeName = "nvarchar(256)")]
    public string Email { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    [Column("password_hash", TypeName = "nvarchar(500)")]
    public string PasswordHash { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    [Column("phone_number", TypeName = "nvarchar(20)")]
    public string PhoneNumber { get; set; } = string.Empty;

    [MaxLength(500)]
    [Column("profile_picture_url", TypeName = "nvarchar(500)")]
    public string? ProfilePictureUrl { get; set; }

    // BR-01 / §6.1: governorate + city are profile fields; the device location
    // is derived from the owner's profile — never entered per listing.
    [Column("governorate_id")]
    public int GovernorateId { get; set; }
    public Governorate? Governorate { get; set; }

    [Column("city_id")]
    public int CityId { get; set; }
    public City? City { get; set; }

    [Column("is_email_verified")]
    public bool IsEmailVerified { get; set; }

    [Column("is_phone_verified")]
    public bool IsPhoneVerified { get; set; }

    [Required, MaxLength(20)]
    [Column("verification_status", TypeName = "nvarchar(20)")]
    public string VerificationStatus { get; set; } = Statuses.Verification.Pending;

    [Column("is_suspended")]
    public bool IsSuspended { get; set; }

    [Column("created_at", TypeName = "datetime2")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
    public ICollection<Device> Devices { get; set; } = new List<Device>();
}

[Table("governorates")]
public class Governorate
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Required, MaxLength(100)]
    [Column("name", TypeName = "nvarchar(100)")]
    public string Name { get; set; } = string.Empty;

    public ICollection<City> Cities { get; set; } = new List<City>();
}

[Table("cities")]
public class City
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("governorate_id")]
    public int GovernorateId { get; set; }
    public Governorate? Governorate { get; set; }

    [Required, MaxLength(100)]
    [Column("name", TypeName = "nvarchar(100)")]
    public string Name { get; set; } = string.Empty;
}

[Table("shipping_fees")]
public class ShippingFee
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("from_governorate_id")]
    public int FromGovernorateId { get; set; }
    public Governorate? FromGovernorate { get; set; }

    [Column("to_governorate_id")]
    public int ToGovernorateId { get; set; }
    public Governorate? ToGovernorate { get; set; }

    // BR-02: Total = device price + shipping fee. Example 5000 + 200 = 5200 EGP.
    [Column("fee", TypeName = "decimal(10,2)")]
    public decimal Fee { get; set; }
}

[Table("system_settings")]
public class SystemSetting
{
    [Key]
    [Required, MaxLength(100)]
    [Column("key", TypeName = "nvarchar(100)")]
    public string Key { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    [Column("value", TypeName = "nvarchar(500)")]
    public string Value { get; set; } = string.Empty;

    [Column("updated_at", TypeName = "datetime2")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
