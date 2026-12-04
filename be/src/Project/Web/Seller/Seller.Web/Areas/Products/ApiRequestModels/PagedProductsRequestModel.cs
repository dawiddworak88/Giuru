using Foundation.ApiExtensions.Models.Request;
using System;

namespace Seller.Web.Areas.Products.ApiRequestModels
{
    public class PagedProductsRequestModel : PagedRequestModelBase
    {
        public bool? HasPrimaryProduct { get; set; }
        public Guid? CategoryId { get; set; }
    }
}
