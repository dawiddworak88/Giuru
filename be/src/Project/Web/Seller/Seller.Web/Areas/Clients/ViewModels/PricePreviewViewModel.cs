using Foundation.PageContent.Components.ListItems.ViewModels;
using System.Collections.Generic;

namespace Seller.Web.Areas.Clients.ViewModels
{
    public class PricePreviewViewModel
    {
        public string Title { get; set; }
        public IEnumerable<ListItemViewModel> Clients { get; set; } = new List<ListItemViewModel>();
        public string SearchApiUrl { get; set; }
        public int DefaultItemsPerPage { get; set; }
        public string ClientLabel { get; set; }
        public string SelectClientLabel { get; set; }
        public string SearchLabel { get; set; }
        public string ImageLabel { get; set; }
        public string NameLabel { get; set; }
        public string SkuLabel { get; set; }
        public string PriceLabel { get; set; }
        public string NoPriceLabel { get; set; }
        public string SelectClientToPreviewPricesLabel { get; set; }
        public string PricesHiddenForClientLabel { get; set; }
        public string NoResultsLabel { get; set; }
        public string RowsPerPageLabel { get; set; }
        public string DisplayedRowsLabel { get; set; }
        public string GeneralErrorMessage { get; set; }
    }
}
