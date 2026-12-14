namespace Seller.Web.Areas.Products.Definitions
{
    public static class ProductsConstants
    {
        public struct ProductCardDefinitions
        {
            public static readonly string DefaultDefinitionType = "string";
        }

        public struct Limits
        {
            public static readonly long VideoFileSizeLimit = 10_000_000;
            public static readonly long Model3DFileSizeLimit = 25_000_000;
        }
    }
}
