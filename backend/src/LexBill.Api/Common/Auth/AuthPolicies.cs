namespace LexBill.Api.Common.Auth;

public static class AuthPolicies
{
    public const string AdminOnly = "AdminOnly";
    public const string BillingAccess = "BillingAccess";
    public const string LegalOps = "LegalOps";
    public const string ContactsWrite = "ContactsWrite";
    public const string ReportsAccess = "ReportsAccess";
    public const string AnyMember = "AnyMember";

    public const string FirmAdmin = "FirmAdmin";
    public const string Attorney = "Attorney";
    public const string Billing = "Billing";
    public const string Staff = "Staff";
}
