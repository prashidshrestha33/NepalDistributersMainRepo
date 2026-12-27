using System;

namespace Marketplace.Model.Models
{
    public class CreditConfigDto
    {
        public decimal CreditPrice { get; set; } = 500;
        public int SellerPerOrder { get; set; } = 1;
        public int BuyerPerOrder { get; set; } = 1;
        public string UseMultiCredit { get; set; } = "y";
        public string QrImage { get; set; } = "";
        public string RemarksText { get; set; } = "Please mention your name, email, and amount of credit you want to buy in the receipt remarks";
    }

    public class CreditRequestRowDto
    {
        public long RequestId { get; set; }
        public long CompanyId { get; set; }
        public int Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public string? Status { get; set; }
    }

    public class CreditRecipientDto
    {
        public long UserId { get; set; }
        public long? CompanyId { get; set; }
        public string? Email { get; set; }
        public string? FmcToken { get; set; }
    }

    public class CreditIssueInfoDto
    {
        public long RequestId { get; set; }
        public string? UserEmail { get; set; }
        public string? UserName { get; set; }
        public string? CompanyName { get; set; }
    }
}
