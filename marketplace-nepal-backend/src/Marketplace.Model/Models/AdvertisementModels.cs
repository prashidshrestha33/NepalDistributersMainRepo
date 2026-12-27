using System;
using System.Collections.Generic;

namespace Marketplace.Model.Models
{
    public class AdvertisementDto
    {
        public long AdvertisementId { get; set; }
        public string? CompanyType { get; set; }
        public long? CompanyId { get; set; }
        public string? CompanyName { get; set; }
        public string? Note { get; set; }
        public bool ShowInNoticeBoard { get; set; }
        public bool ShowInBanner { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public string? CreatedBy { get; set; }
        public List<string> Images { get; set; } = new();
    }
}
