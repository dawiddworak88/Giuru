using System;

namespace Seller.Web.Areas.Clients.ApiResponseModels
{
    public class PricePreviewItemResponseModel
    {
        public Guid Id { get; set; }
        public string Sku { get; set; }
        public string Name { get; set; }
        public string CategoryName { get; set; }
        public string ImageUrl { get; set; }
        public decimal? Price { get; set; }
        public string CurrencyCode { get; set; }
    }
}
