using Microsoft.EntityFrameworkCore;
using UsedMedicalDevicesMarketplace.Models;
using UsedMedicalDevicesMarketplace.Services;

namespace UsedMedicalDevicesMarketplace.Data;

/// <summary>
/// Idempotent seed: lookup data (roles, governorates, cities, shipping fees,
/// system settings) + demo accounts and sample transactions.
/// Demo password for every demo account: "Demo@1234" (see PasswordHasher.DemoPasswordHash).
/// The same rows exist in database/CreateDatabase.sql so both setup paths agree.
/// </summary>
public static class SeedData
{
    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.MigrateAsync();

        if (!await db.Roles.AnyAsync())
        {
            db.Roles.AddRange(
                new Role { Name = Statuses.Role.User },
                new Role { Name = Statuses.Role.Admin },
                new Role { Name = Statuses.Role.Reviewer });
            await db.SaveChangesAsync();
        }

        if (!await db.Governorates.AnyAsync())
        {
            var names = new[]
            {
                "Cairo", "Giza", "Alexandria", "Qalyubia", "Dakahlia", "Sharqia", "Gharbia",
                "Monufia", "Beheira", "Kafr El Sheikh", "Fayoum", "Beni Suef", "Minya",
                "Assiut", "Sohag", "Qena", "Luxor", "Aswan", "Red Sea", "New Valley",
                "Matrouh", "North Sinai", "South Sinai", "Port Said", "Suez", "Ismailia", "Damietta"
            };
            db.Governorates.AddRange(names.Select(n => new Governorate { Name = n }));
            await db.SaveChangesAsync();
        }

        if (!await db.Cities.AnyAsync())
        {
            // (governorateId, city name)
            var cities = new (int, string)[]
            {
                (1, "Nasr City"), (1, "Maadi"), (1, "Heliopolis"),
                (2, "Dokki"), (2, "6th of October"), (2, "Haram"),
                (3, "Smouha"), (3, "Sidi Gaber"),
                (4, "Banha"), (4, "Shubra El Kheima"),
                (5, "Mansoura"), (6, "Zagazig"), (7, "Tanta"),
                (8, "Shebin El Kom"), (9, "Damanhour"), (11, "Fayoum City"),
                (13, "Minya City"), (14, "Assiut City"), (15, "Sohag City"),
                (18, "Aswan City"), (24, "Port Said City"), (25, "Suez City"),
                (26, "Ismailia City"), (27, "Damietta City")
            };
            db.Cities.AddRange(cities.Select(c => new City { GovernorateId = c.Item1, Name = c.Item2 }));
            await db.SaveChangesAsync();
        }

        if (!await db.ShippingFees.AnyAsync())
        {
            var fees = new (int, int, decimal)[]
            {
                (1, 1, 50), (2, 2, 50), (3, 3, 50), (4, 4, 50), (5, 5, 50),
                (1, 2, 100), (2, 1, 100), (1, 4, 120), (4, 1, 120),
                (1, 3, 200), (3, 1, 200), (2, 3, 200), (3, 2, 200),
                (1, 5, 200), (1, 14, 250), (1, 18, 300)
            };
            db.ShippingFees.AddRange(fees.Select(f =>
                new ShippingFee { FromGovernorateId = f.Item1, ToGovernorateId = f.Item2, Fee = f.Item3 }));
            await db.SaveChangesAsync();
        }

        if (!await db.SystemSettings.AnyAsync())
        {
            db.SystemSettings.AddRange(
                new SystemSetting { Key = "PlatformCommissionPercent", Value = "0" },
                new SystemSetting { Key = "DefaultShippingFeeSameGovernorate", Value = "50" },
                new SystemSetting { Key = "DefaultShippingFeeOtherGovernorate", Value = "150" },
                new SystemSetting { Key = "SiteName", Value = "Used Medical Devices Marketplace" });
            await db.SaveChangesAsync();
        }

        if (!await db.Users.AnyAsync())
        {
            var adminRole = await db.Roles.SingleAsync(r => r.Name == Statuses.Role.Admin);
            var reviewerRole = await db.Roles.SingleAsync(r => r.Name == Statuses.Role.Reviewer);
            var userRole = await db.Roles.SingleAsync(r => r.Name == Statuses.Role.User);

            User Make(string name, string email, string phone, int gov, int city, string role, Role roleEntity) => new()
            {
                FullName = name,
                Email = email,
                PhoneNumber = phone,
                PasswordHash = PasswordHasher.DemoPasswordHash,
                GovernorateId = gov,
                CityId = city,
                IsEmailVerified = true,
                IsPhoneVerified = true,
                VerificationStatus = Statuses.Verification.Verified,
                CreatedAt = DateTime.UtcNow,
                UserRoles = new List<UserRole> { new() { Role = roleEntity } }
            };

            var admin = Make("System Admin", "admin@demo.local", "01000000001", 1, 1, "Admin", adminRole);
            var reviewer = Make("Dr. Reviewer", "reviewer@demo.local", "01000000002", 1, 2, "Reviewer", reviewerRole);
            var seller = Make("Ahmed Seller", "seller@demo.local", "01000000003", 1, 1, "User", userRole);
            var buyer = Make("Mona Buyer", "buyer@demo.local", "01000000004", 2, 4, "User", userRole);
            var donor = Make("Khaled Donor", "donor@demo.local", "01000000005", 3, 7, "User", userRole);
            var beneficiary = Make("Sara Beneficiary", "beneficiary@demo.local", "01000000006", 2, 5, "User", userRole);

            db.Users.AddRange(admin, reviewer, seller, buyer, donor, beneficiary);
            await db.SaveChangesAsync();

            // ---- Sample devices (one in each key state) ----
            var wheelchair = new Device
            {
                OwnerId = seller.Id, Name = "Wheelchair", Brand = "Invacare", Model = "Tracer IV",
                YearOfPurchase = 2022, UsageDuration = "1 year", OriginalPrice = 9000, ListingPrice = 5000,
                Description = "Manual wheelchair in good working condition, new tyres.",
                ListingType = Statuses.ListingType.Sale, Status = Statuses.Device.Available,
                Condition = "Good", HasVerifiedBadge = true
            };
            var concentrator = new Device
            {
                OwnerId = donor.Id, Name = "Oxygen Concentrator", Brand = "Philips", Model = "EverFlo",
                YearOfPurchase = 2021, UsageDuration = "2 years", OriginalPrice = 18000, ListingPrice = 0,
                Description = "Donated oxygen concentrator, serviced regularly.",
                ListingType = Statuses.ListingType.Donation, Status = Statuses.Device.Available,
                Condition = "Good", HasVerifiedBadge = true
            };
            var bpMonitor = new Device
            {
                OwnerId = seller.Id, Name = "Blood Pressure Monitor", Brand = "Omron", Model = "M7",
                YearOfPurchase = 2023, UsageDuration = "6 months", OriginalPrice = 2500, ListingPrice = 1200,
                Description = "Upper-arm blood pressure monitor with cuff.",
                ListingType = Statuses.ListingType.Sale, Status = Statuses.Device.PendingCheck,
                Condition = "Like New", HasVerifiedBadge = false
            };
            var bed = new Device
            {
                OwnerId = seller.Id, Name = "Hospital Bed", Brand = "Stryker", Model = "Prime",
                YearOfPurchase = 2020, UsageDuration = "3 years", OriginalPrice = 30000, ListingPrice = 15000,
                Description = "Electric hospital bed, adjustable height and backrest.",
                ListingType = Statuses.ListingType.Sale, Status = Statuses.Device.Reserved,
                Condition = "Good", HasVerifiedBadge = true
            };
            var nebulizer = new Device
            {
                OwnerId = seller.Id, Name = "Nebulizer", Brand = "Omron", Model = "C28P",
                YearOfPurchase = 2022, UsageDuration = "1 year", OriginalPrice = 1500, ListingPrice = 800,
                Description = "Compressor nebulizer, barely used.",
                ListingType = Statuses.ListingType.Sale, Status = Statuses.Device.Sold,
                Condition = "Good", HasVerifiedBadge = true
            };
            var crutches = new Device
            {
                OwnerId = donor.Id, Name = "Crutches (Pair)", Brand = "Drive", Model = "Standard",
                YearOfPurchase = 2023, UsageDuration = "3 months", OriginalPrice = 600, ListingPrice = 0,
                Description = "Donated aluminium crutches, adjustable.",
                ListingType = Statuses.ListingType.Donation, Status = Statuses.Device.Donated,
                Condition = "Good", HasVerifiedBadge = true
            };
            db.Devices.AddRange(wheelchair, concentrator, bpMonitor, bed, nebulizer, crutches);
            await db.SaveChangesAsync();

            foreach (var d in new[] { wheelchair, concentrator, bpMonitor, bed, nebulizer, crutches })
                db.DeviceMedia.Add(new DeviceMedia
                {
                    DeviceId = d.Id, FileUrl = "/images/placeholder-device.svg", MediaType = "Photo"
                });
            await db.SaveChangesAsync();

            // Technical case awaiting the Reviewer for the pending blood-pressure monitor.
            db.Cases.Add(new Case
            {
                CaseType = Statuses.CaseType.Technical, DeviceId = bpMonitor.Id,
                SubmittedByUserId = seller.Id, ReviewerId = reviewer.Id, Status = Statuses.Case.Pending
            });

            // ---- Sample completed sale (nebulizer): 800 + 50 shipping = 850 EGP ----
            var completedOrder = new Order
            {
                BuyerId = buyer.Id, SellerId = seller.Id, DeviceId = nebulizer.Id,
                DevicePrice = 800, ShippingFee = 50, CommissionPercent = 0, CommissionAmount = 0,
                TotalAmount = 850, OrderStatus = Statuses.Order.Completed,
                DeliveryAddress = "12 Dokki St, Giza", DeliveryGovernorateId = 2, DeliveryCityId = 4,
                CompletedAt = DateTime.UtcNow.AddDays(-2)
            };
            db.Orders.Add(completedOrder);
            await db.SaveChangesAsync();
            var completedPayment = new Payment
            {
                OrderId = completedOrder.Id, Provider = "MockGateway",
                ProviderTransactionId = "MOCK-SEED-0001", Amount = 850,
                Status = Statuses.Payment.Settled, PaidAt = DateTime.UtcNow.AddDays(-3)
            };
            db.Payments.Add(completedPayment);
            db.Settlements.Add(new Settlement
            {
                OrderId = completedOrder.Id, SellerId = seller.Id, Amount = 800,
                Status = Statuses.Settlement.Settled, SettledAt = DateTime.UtcNow.AddDays(-2)
            });
            db.Deliveries.Add(new Delivery
            {
                OrderId = completedOrder.Id, ShippingProvider = "Demo Courier", TrackingNumber = "DEMO-0001",
                Status = Statuses.Delivery.Accepted, InspectionResult = "Accepted",
                UpdatedByAdminId = admin.Id
            });
            db.Reviews.Add(new Review
            {
                ReviewerUserId = buyer.Id, ReviewedUserId = seller.Id, OrderId = completedOrder.Id,
                Rating = 5, Comment = "Device exactly as described, fast delivery."
            });

            // ---- Sample open sale (hospital bed): 15000 + 100 shipping = 15100 EGP ----
            var openOrder = new Order
            {
                BuyerId = buyer.Id, SellerId = seller.Id, DeviceId = bed.Id,
                DevicePrice = 15000, ShippingFee = 100, CommissionPercent = 0, CommissionAmount = 0,
                TotalAmount = 15100, OrderStatus = Statuses.Order.Reserved,
                DeliveryAddress = "12 Dokki St, Giza", DeliveryGovernorateId = 2, DeliveryCityId = 4
            };
            db.Orders.Add(openOrder);
            await db.SaveChangesAsync();
            db.Payments.Add(new Payment
            {
                OrderId = openOrder.Id, Provider = "MockGateway",
                ProviderTransactionId = "MOCK-SEED-0002", Amount = 15100,
                Status = Statuses.Payment.Held, PaidAt = DateTime.UtcNow.AddDays(-1)
            });
            db.Deliveries.Add(new Delivery
            {
                OrderId = openOrder.Id, ShippingProvider = "Demo Courier", TrackingNumber = "DEMO-0002",
                Status = Statuses.Delivery.InTransit, UpdatedByAdminId = admin.Id
            });

            // ---- Sample donation request (oxygen concentrator) ----
            var donationRequest = new DonationRequest
            {
                DeviceId = concentrator.Id, BeneficiaryId = beneficiary.Id,
                RequiredDeviceDesc = "Oxygen concentrator for home use, 5L/min.",
                RequiredMedicalUse = "COPD — continuous home oxygen therapy.",
                IdentityStatus = Statuses.Verification.Verified,
                MedicalStatus = Statuses.Verification.Pending,
                Status = Statuses.DonationRequest.UnderReview
            };
            db.DonationRequests.Add(donationRequest);
            await db.SaveChangesAsync();
            db.DonationDocuments.AddRange(
                new DonationDocument
                {
                    DonationRequestId = donationRequest.Id, DocumentType = "NationalId",
                    FileUrl = "/uploads/seed/national-id.pdf"
                },
                new DonationDocument
                {
                    DonationRequestId = donationRequest.Id, DocumentType = "MedicalReport",
                    FileUrl = "/uploads/seed/medical-report.pdf"
                });
            db.Cases.Add(new Case
            {
                CaseType = Statuses.CaseType.Medical, DonationRequestId = donationRequest.Id,
                SubmittedByUserId = beneficiary.Id, ReviewerId = reviewer.Id, Status = Statuses.Case.Pending
            });

            db.Notifications.AddRange(
                new Notification
                {
                    UserId = seller.Id, Type = "ListingApproved", Title = "Your listing was approved",
                    Body = "Wheelchair (Invacare Tracer IV) is now Available on the marketplace.",
                    Channel = "InApp"
                },
                new Notification
                {
                    UserId = buyer.Id, Type = "OrderUpdate", Title = "Your order is in transit",
                    Body = "Hospital Bed order #2 is In Transit.",
                    Channel = "InApp"
                },
                new Notification
                {
                    UserId = reviewer.Id, Type = "CaseAssigned", Title = "New case awaiting review",
                    Body = "Technical case for Blood Pressure Monitor (Omron M7) is pending.",
                    Channel = "InApp"
                });

            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = admin.Id, Action = "ApproveListing", EntityType = "Device",
                EntityId = wheelchair.Id, PreviousStatus = Statuses.Device.PendingCheck,
                NewStatus = Statuses.Device.Available, AdditionalInfo = "Seeded approval."
            });

            await db.SaveChangesAsync();
        }
    }
}
