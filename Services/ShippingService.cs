using System.Globalization;
using Microsoft.EntityFrameworkCore;
using UsedMedicalDevicesMarketplace.Data;

namespace UsedMedicalDevicesMarketplace.Services;

public interface IShippingService
{
    Task<decimal> GetFeeAsync(int fromGovernorateId, int toGovernorateId);
    decimal CalculateTotal(decimal devicePrice, decimal shippingFee);
}

/// <summary>
/// Shipping fees (BR-02): look up the shipping_fees table for the
/// from/to governorate pair; fall back to the system_settings defaults
/// (same governorate 50 EGP, other governorate 150 EGP).
/// Total = device price + shipping fee.
/// </summary>
public class ShippingService : IShippingService
{
    private readonly AppDbContext _db;

    public ShippingService(AppDbContext db) => _db = db;

    public async Task<decimal> GetFeeAsync(int fromGovernorateId, int toGovernorateId)
    {
        var fee = await _db.ShippingFees
            .Where(s => s.FromGovernorateId == fromGovernorateId && s.ToGovernorateId == toGovernorateId)
            .Select(s => (decimal?)s.Fee)
            .FirstOrDefaultAsync();

        if (fee.HasValue) return fee.Value;

        var key = fromGovernorateId == toGovernorateId
            ? "DefaultShippingFeeSameGovernorate"
            : "DefaultShippingFeeOtherGovernorate";
        var fallback = fromGovernorateId == toGovernorateId ? 50m : 150m;

        var setting = await _db.SystemSettings
            .Where(s => s.Key == key)
            .Select(s => s.Value)
            .FirstOrDefaultAsync();

        return setting is not null && decimal.TryParse(setting, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : fallback;
    }

    public decimal CalculateTotal(decimal devicePrice, decimal shippingFee) => devicePrice + shippingFee;
}
