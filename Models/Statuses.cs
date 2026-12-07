namespace UsedMedicalDevicesMarketplace.Models;

/// <summary>All status / type string constants (BRD §48 state machines, BR-01..BR-11).
/// Stored as nvarchar in SQL Server, exactly as the ERD defines.</summary>
public static class Statuses
{
    public static class Role
    {
        public const string User = "User";
        public const string Admin = "Admin";
        public const string Reviewer = "Reviewer";
    }

    public static class Device
    {
        public const string Draft = "Draft";
        public const string PendingCheck = "PendingCheck";
        public const string Available = "Available";
        public const string Reserved = "Reserved";
        public const string Sold = "Sold";
        public const string Donated = "Donated";
        public const string Unavailable = "Unavailable";
        public const string Rejected = "Rejected";
    }

    public static class ListingType
    {
        public const string Sale = "Sale";
        public const string Donation = "Donation";
    }

    public static class Order
    {
        public const string Created = "Created";
        public const string PaymentPending = "PaymentPending";
        public const string Paid = "Paid";
        public const string Confirmed = "Confirmed";
        public const string Reserved = "Reserved";
        public const string Shipped = "Shipped";
        public const string DeliveryAttempt = "DeliveryAttempt";
        public const string Accepted = "Accepted";
        public const string Completed = "Completed";
        public const string Settled = "Settled";
        public const string Rejected = "Rejected";
        public const string Disputed = "Disputed";
        public const string Resolved = "Resolved";
        public const string Refunded = "Refunded";
        public const string Cancelled = "Cancelled";
    }

    public static class Payment
    {
        public const string Pending = "Pending";
        public const string Initiated = "Initiated";
        public const string Paid = "Paid";
        public const string Held = "Held";
        public const string Settled = "Settled";
        public const string Disputed = "Disputed";
        public const string Refunded = "Refunded";
        public const string PartiallyRefunded = "PartiallyRefunded";
        public const string Failed = "Failed";
    }

    public static class Refund
    {
        public const string Pending = "Pending";
        public const string Initiated = "Initiated";
        public const string Refunded = "Refunded";
        public const string Failed = "Failed";
    }

    public static class CaseType
    {
        public const string Medical = "Medical";
        public const string Technical = "Technical";
    }

    public static class Case
    {
        public const string Pending = "Pending";
        public const string UnderReview = "UnderReview";
        public const string AdditionalInfoRequired = "AdditionalInfoRequired";
        public const string Verified = "Verified";
        public const string Rejected = "Rejected";
    }

    public static class DonationRequest
    {
        public const string Pending = "Pending";
        public const string UnderReview = "UnderReview";
        public const string Approved = "Approved";
        public const string Rejected = "Rejected";
        public const string Fulfilled = "Fulfilled";
    }

    public static class Verification
    {
        public const string Pending = "Pending";
        public const string Verified = "Verified";
        public const string Rejected = "Rejected";
    }

    public static class Delivery
    {
        public const string Created = "Created";
        public const string Collected = "Collected";
        public const string InTransit = "InTransit";
        public const string DeliveryAttempt = "DeliveryAttempt";
        public const string Delivered = "Delivered";
        public const string Accepted = "Accepted";
        public const string Rejected = "Rejected";
    }

    public static class Dispute
    {
        public const string Open = "Open";
        public const string Resolved = "Resolved";
    }

    public static class Settlement
    {
        public const string Pending = "Pending";
        public const string Settled = "Settled";
        public const string Failed = "Failed";

        /// <summary>A released settlement that was clawed back by a later
        /// dispute refund (the sale was unwound after acceptance).</summary>
        public const string Reversed = "Reversed";
    }
}
