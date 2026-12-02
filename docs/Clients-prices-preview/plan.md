# Clients Prices Preview: implementation plan

Terms follow [CONTEXT.md](../../CONTEXT.md). What the feature does and why is in [spec.md](./spec.md). This plan covers only how it gets built and in which PRs.

## Goal

A "Price preview" page in the Seller portal, gated by `IsGrulaConfigured`. The Seller picks a Client, a Price type (Regular or Outlet), an optional pricing date and an optional product category. The page then shows a paged, searchable list of the Seller's product variants, with their category and the price Grula gives that Client. Nothing is stored and no Discount Code is ever applied.

## What already exists and is reused

- **Pricing path.** `IProductPricingService.GetPricesAsync(priceProductsFactory, priceClientFactory, pricingDate)` in `Foundation.Pricing` takes lazy `Func<Task<...>>` delegates and already does three things:
  - it applies the Grula gate and the price-visibility rule;
  - it calls Grula in batches of 100;
  - it returns a positional `PricedProducts` that cannot be read past a short Grula response.

  Its `pricingDate` is optional and defaults to `DateTime.UtcNow`.
- **Seller pricing helpers.** `IPriceClientResolver` (implemented by `ClientRepositoryPriceClientResolver`) builds the Client side of the price request via `ResolveAsync(clientId, discountCode, token)`. `IPriceProductFactory.CreateAsync(products, isOutletPurchase)` builds the product side and sets the Outlet Price Driver.
- **Price visibility.** `IPriceService.CanSeePrices(clientId)` applies the `EnablePricesForClients` rule.
- **Products.** `IProductsRepository.GetProductsAsync(token, language, searchTerm, hasPrimaryProduct, sellerId, pageIndex, itemsPerPage, orderBy)` already returns `PagedResults` with a `Total`. `pageIndex` is 1-based (`Constants.DefaultPageIndex = 1`), `sellerId` receives the Seller's `organisationId`, and its search matches name or SKU.
- **Order form endpoint is not reused.** `ProductsApiController.GetProductsQuantities` prices a page of products for a Client, but its response is a bare list with no total. It also loads stock, outlet stock and lead times, which the preview doesn't need. The preview gets its own endpoint instead.
- **Discount codes as the model.** The Discount codes feature (PRs #589–#591) is the pattern for everything else:
  - Grula gate in the page and API controllers;
  - tile and drawer entry inserted after a given tile;
  - page and model builders in the `Clients` area;
  - SSR page registered in `webpack.config.js` and `server/middleware/renderer.js`;
  - unit tests in `Giuru.UnitTests/Clients/DiscountCodes`.
- **Client list.** The Seller `OrderFormModelBuilder` preloads Clients with `IClientsRepository.GetAllClientsAsync` and leaves out disabled Clients. The preview does the same.

## Decisions taken while planning

These are implementation details not covered by the spec:

- **Disabled Clients:** they are not offered in the Client picker, the same as on the order form.
- **"Prices are hidden for this Client":** the API answers with `pricesHidden: true` and no products. It never queries the catalog or Grula. The page shows the notice in place of the table.
- **Pricing date on the wire:** a date-only `yyyy-MM-dd` value in a `pricingDate` query parameter, bound to `DateOnly?`. It is converted to `DateTime` at 00:00 with `DateTimeKind.Utc`. When it is absent, the service's `DateTime.UtcNow` default applies.
- **Image:** the first product image, served through `IMediaService.GetMediaUrl` at `OrdersConstants.Basket.BasketProductImageMaxWidth` (`250`, used for Basket images), guarded so a missing/`Guid.Empty` image returns `null`.
- **Price formatting:** two decimals followed by the currency code, the same as the Seller order form.
- **Page size:** `Constants.DefaultItemsPerPage` (`25`, from `Foundation.GenericRepository.Definitions.Constants`), the same as other Seller catalogs. The API normalizes `pageIndex <= 0` to `Constants.DefaultPageIndex` (`1`) and clamps `itemsPerPage` (`<= 0` defaults to `Constants.DefaultItemsPerPage`, capped at `Constants.MaxItemsPerPage` = `100`). This keeps every page to a single Grula batch and ensures `PagedResults.PageSize` is always positive so `PagedResults.PageCount` cannot throw `DivideByZeroException` on serialization.
- **Logic in a service:** the API logic lives in a small `IPricePreviewService` behind a thin controller, so it can be unit-tested without HTTP.

## Pull requests

Every PR targets `develop`, stays behind the Grula gate, and leaves `develop` releasable. No PR depends on a release order. Code PRs include unit tests in `Giuru.UnitTests`. Integration tests run locally only (they are excluded from CI), and their result goes in the PR description.

### PR 1: Docs + Price Preview API

Branch `chore/Added_clients_prices_preview`, the current branch. Backend only. There is no UI, and nothing links to the endpoint yet.

1. **Docs.** Commit `CONTEXT.md` (the **Price Preview** term), `docs/Clients-prices-preview/spec.md` and this plan.
2. **Response models** in `Seller.Web/Areas/Clients/ApiResponseModels/`:
   - `PricePreviewItemResponseModel`: `Id`, `Sku`, `Name`, `ImageUrl`, `Price` (`decimal?`), `CurrencyCode`.
   - `PricePreviewResponseModel`: `PricesHidden` (`bool`) and `PagedItems` (`PagedResults<IEnumerable<PricePreviewItemResponseModel>>`).
3. **Service** in `Seller.Web/Areas/Clients/Services/PricePreview/`:
   - Interface: `IPricePreviewService.GetAsync(token, language, organisationId, clientId, searchTerm, isOutlet, pricingDate, pageIndex, itemsPerPage)`.
   - Normalize `pageIndex` (`<= 0` → `Constants.DefaultPageIndex`) and `itemsPerPage` (`<= 0` → `Constants.DefaultItemsPerPage`, capped at `Constants.MaxItemsPerPage`).
   - If `CanSeePrices(clientId)` is false, return `PricesHidden = true` with an empty `PagedResults` using the positive normalized `itemsPerPage` (never `0`, because `PagedResults.PageCount` divides by `PageSize`). Stop there: no products are loaded and Grula is not called.
   - Load the page of products with `hasPrimaryProduct: true`, so only variants are listed (the same filter as the Seller order form's product lookup), and `orderBy: null`. Null-guard `products?.Data`; if the page is empty, return an empty `PagedResults` (preserving `Total` and positive `PageSize`) without resolving the Client or calling Grula.
   - Price the page through `IProductPricingService.GetPricesAsync` using lazy delegates:
     - products: `() => _priceProductFactory.CreateAsync(productsList, isOutletPurchase: isOutlet)`;
     - Client: `() => _priceClientResolver.ResolveAsync(clientId, discountCode: null, token)`;
     - date: `pricingDate?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)`.
   - Note: primary products are indexed with `PrimaryProductSku = null` and skipped by `PriceService.GetPrices`, so they could only ever show "No price". That is why they are not listed.
   - Map each product to an item by position with `PricedProducts.ElementAtOrDefault(i)`. A null price leaves `Price` and `CurrencyCode` null. Set `ImageUrl` via `IMediaService.GetMediaUrl(firstImage, OrdersConstants.Basket.BasketProductImageMaxWidth)` only when `firstImage != Guid.Empty` (otherwise `null`).
   - Pass `Total` through unchanged.
4. **Controller** `Seller.Web/Areas/Clients/ApiControllers/PricePreviewApiController.cs`, `[Area("Clients")]`:
   - `GET Get(Guid? clientId, string searchTerm, bool isOutlet, DateOnly? pricingDate, int pageIndex, int itemsPerPage)`.
   - It returns 404 when `IsGrulaConfigured` is false, and 400 when `!clientId.HasValue` or `!ModelState.IsValid` (since `BaseApiController` has no `[ApiController]`, an invalid `pricingDate` query value would otherwise silently bind to `null` and price for "now").
   - The Seller's `organisationId` is read from the claims, as `ProductsApiController` does. The call goes to the service, and the result comes back with 200.
5. **DI.** Register the service in `Areas/Clients/DependencyInjection/CompositionRoot.cs`.
6. **Unit tests** in `Giuru.UnitTests/Clients/PricePreview/`, with substitutes for the repository, resolver (`IPriceClientResolver`), factory, pricing service, media service and price service:
   - `PricePreviewServiceTests` (the `IProductPricingService` substitute must invoke both factory delegates when returning prices, as in `SearchProductsCatalogModelBuilderTests`):
     - with prices hidden, the result is hidden with a positive `PageSize` (valid `PageCount`), and the products repository and pricing service get no calls;
     - with an empty product page, the resolver and pricing service get no calls;
     - `pageIndex <= 0` defaults to `DefaultPageIndex` and `itemsPerPage` is defaulted/clamped to `1..MaxItemsPerPage`;
     - `isOutlet` reaches the price-product factory;
     - the resolver is called with a null Discount Code;
     - a pricing date of `2026-12-01` becomes `2026-12-01T00:00:00Z`, and no date passes `null`;
     - prices map by position, a missing price gives a null price, `PricedProducts.Empty` gives all null, and a product with no image gets `ImageUrl = null` without calling `IMediaService.GetMediaUrl`;
     - `Total` and paging are passed through.
   - `PricePreviewApiControllerTests`: Grula off returns 404 without calling the service; a missing `clientId` or invalid `ModelState` (e.g. malformed `pricingDate`) returns 400 without calling the service.
7. **Integration test** in `Giuru.IntegrationTests/PricePreviewTests.cs` (in `[Collection(nameof(ApiCollection))]`, following `DiscountCodeManagementTests.cs`), run locally. Create a temporary Client with a fresh `OrganisationId` via `ClientHelper.CreateClientAsync` and delete it in `finally` via `ClientHelper.DeleteClientAsync` (so `SellerWebTests.CreateUpdateClientAndGet_ReturnsClient`'s `Total == 1` assertion stays intact). Create a primary product and two of its variants with a unique SKU prefix via `InventoryHelper.CreateProductAndAddToStockAsync` (waits for Elasticsearch indexing), then call the endpoint and check:
   - searching by the unique prefix returns `Total == 2`, the two variants without the primary product (the shared Elasticsearch index contains products from other tests);
   - searching by one product's full SKU narrows the list to `Total == 1`;
   - prices are null, because Grula is configured to an unreachable URL in `ApiFixture`;
   - `pricesHidden` is false.

### PR 2: Seller page, tile and drawer entry (Regular prices, now)

The first user-visible PR. It prices Regular purchases at the current moment. The API's other parameters are left at their defaults.

1. **Icon.** Add `IconsConstants.PricePreview = "Tag"`. Both `MenuTiles` (`Tile.js`) and `DrawerMenu` (`Header.js`) resolve `react-feather` icons dynamically by name, and `Tag` is exported (reusing the same icon as `IconsConstants.Outlet`).
2. **Tile and drawer entry.**
   - In `MenuTilesModelBuilder`, inside the existing `IsGrulaConfigured` block, insert the "Price preview" tile right after the Discount codes tile.
   - In `DrawerMenuModelBuilder`, add the entry after Discount codes in the Orders group.
   - Both link to `Index` of `PricePreview` in the `Clients` area.
3. **Page controller** `Areas/Clients/Controllers/PricePreviewController.cs`. `Index` returns 404 when Grula is off, otherwise it builds and returns the page, following `DiscountCodesController`.
4. **View models and builders** in `Areas/Clients/`:
   - `PricePreviewPageViewModel`: `Locale`, `Header`, `MenuTiles`, `PricePreview`, `Footer`.
   - `PricePreviewPageModelBuilder` follows `DiscountCodesPageModelBuilder`.
   - `PricePreviewViewModel`, built by `PricePreviewModelBuilder`, carries:
     - `Title`;
     - `Clients` (id and name; enabled Clients only, explicitly sorted by name — `GetAllClientsAsync` does not sort);
     - `SearchApiUrl` (the PR 1 endpoint);
     - `DefaultItemsPerPage`;
     - labels: Client, Search, Image, Name, SKU, Price, No price, the empty-state prompt, the hidden-prices notice, no-results message, pagination labels (`RowsPerPage`, `DisplayedRows`), and the general error message.
   - Register them in `CompositionRoot`.
5. **View.** `Areas/Clients/Views/PricePreview/Index.cshtml`, following `Views/DiscountCodes/Index.cshtml`.
6. **Localisation.**
   - New keys in `ClientResources.{en,de,pl}.resx`: `PricePreview`, `SelectClient`, `SelectClientToPreviewPrices`, `PricesHiddenForClient`, `NoPrice`, `Image`.
   - Reuse the existing `GlobalResources` keys: `Client`, `Search`, `Name`, `Sku`, `Price`, `RowsPerPage`, `DisplayedRows`, `NoResultsLabel`, `AnErrorOccurred`.
7. **Front end** in `fe/projects/Seller.Portal/src/areas/Clients/`:
   - `pages/PricePreviewPage/{PricePreviewPage.js, PricePreviewPage.scss, index.js}`, following `DiscountCodesPage` (passing `props.locale` to `GlobalHelper.initMuiTheme(props.locale)`) and rendering `PricePreview` instead of `Catalog`.
   - `components/PricePreview/{PricePreview.js, PricePreview.scss}`:
     - **Client picker:** a single-select MUI `Autocomplete` over `props.clients` with `isOptionEqualToValue={(option, value) => option.id === value.id}`, filtering by name, shaped like the `DiscountCodeForm` and `OrderForm` pickers. Clearing the Client aborts/ignores any in-flight request, resets the list and returns to the empty-state prompt.
     - **Search box:** disabled until a Client is picked. It searches on Enter, following `Catalog`.
     - **Before a Client is picked:** the empty-state prompt is shown and nothing is fetched.
     - **Fetching:** picking or changing the Client fetches page 1 (`pageIndex: 1`, `page: 0`) and keeps the search term. Omit empty/null optional parameters before calling `QueryStringSerializer.serialize` (it serializes every own property verbatim, including `null`/`undefined`). Guard against out-of-order responses with an `AbortController` or request-sequence ref so rapid changes cannot overwrite newer results with stale prices. Use the store's `SET_IS_LOADING`, `AuthenticationHelper.HandleResponse`, and a toast on error.
     - **Hidden prices:** when `pricesHidden` is true, the notice replaces the table.
     - **Table:** image (rendered only when `imageUrl` is non-empty), name, SKU and price. Check `item.price !== null && item.price !== undefined` (not truthiness) so `0.00` renders as `0.00 CUR` rather than "No price". Show `noResultsLabel` when a Client is selected and prices are not hidden, but no products match.
     - **Paging:** `TablePagination` with `rowsPerPage = defaultItemsPerPage` and `rowsPerPageOptions={[props.defaultItemsPerPage]}`, converting between MUI's 0-based `page` and the API's 1-based `pageIndex` (`pageIndex: newPage + 1`), as in `Catalog`.
   - Register `pricepreviewpage` in `webpack.config.js` and `PricePreviewPage` in `server/middleware/renderer.js`.
8. **Unit tests** in `Giuru.UnitTests/Clients/PricePreview/PricePreviewPageTests.cs`, following `DiscountCodesPageTests`:
   - `Index`: Grula off returns 404 without building the page; Grula on returns the page.
   - Tiles: the tile is right after Discount codes when Grula is on, and absent when it is off.
   - Drawer: the same, for the drawer entry.
   - The view model lists enabled Clients only, sorted by name, and points `SearchApiUrl` at the PR 1 endpoint (stubbing `LinkGenerator.GetPathByAddress<RouteValuesAddress>` so the substitute resolves the URL).
   - Update the existing `DiscountCodesPageTests.Drawer_WhenGrulaIsConfigured_ListsDiscountCodesRightAfterOrders` (which currently asserts exact equality `new[] { "Orders", "Discount codes" }`) so it accommodates the new Price preview entry.
9. **Manual check**, with the result in the PR description:
   - a Seller Portal production build and an SSR render of the page;
   - in the running app: tile placement, empty state, picking a Client, search, paging, "No price" rows, and the hidden notice. For the notice, set `EnablePricesForClients` to a different Client.

### PR 3: Price type, pricing date and product category

The API has accepted the price type and the pricing date since PR 1, so those two are front end and labels only. The product category filter and the Category column need a small backend extension, which ships in this PR. The Catalog API needs no change: `ProductsController.Get` already binds `categoryId`, `ProductSearchRepository.GetAsync` already ANDs it with the search term, the Seller and `hasPrimaryProduct`, and the product response already carries a localized `CategoryName`.

1. **Category filter in the Seller products repository.**
   - Add `CategoryId` (`Guid?`) to `Seller.Web/Areas/Products/ApiRequestModels/PagedProductsRequestModel.cs`. It travels in the query string to the Catalog the same way `HasPrimaryProduct` does.
   - Add a trailing optional parameter `Guid? categoryId = null` to `IProductsRepository.GetProductsAsync` and set it on the request model in `ProductsRepository`. Because it is trailing and optional, the seven other Seller callers stay as they are.
   - The Catalog matches the product's own category exactly (an Elasticsearch `term`), not its subcategories. Products are assigned to leaf categories (the product form offers only those), so the picker offers leaf categories only.
2. **API.**
   - `PricePreviewItemResponseModel`: add `CategoryName`, mapped from `Product.CategoryName`. It comes back with the product page, so no extra call is needed.
   - `IPricePreviewService.GetAsync`: add `Guid? categoryId` right after `searchTerm`, and pass it to `GetProductsAsync`. The prices-hidden short-circuit stays first and is unchanged.
   - `PricePreviewApiController.Get`: add `Guid? categoryId` and pass it through. A malformed `categoryId` makes `ModelState` invalid, so the existing check already returns 400.
   - An unknown category is not validated. It simply gives an empty page (`Total == 0`).
3. **View model.**
   - Add labels to `PricePreviewViewModel`:
     - `PriceType`, `Regular`, `Outlet` (reused from `GlobalResources`);
     - `PricingDate`, `PricingDateHelperText` ("Leave empty for the current price");
     - `CategoryLabel` (reused from `GlobalResources["Category"]`) and `AllCategoriesLabel` (the picker's placeholder when no category is chosen).
   - Add `Categories` (`IEnumerable<ListItemViewModel>`, id and name). `PricePreviewModelBuilder` loads them with the Products area `ICategoriesRepository.GetAllCategoriesAsync(token, language, leafOnly: true, orderBy: nameof(Category.Level))` and orders them by `Level`, then `Name`, as `ProductFormModelBuilder` does. A null result gives an empty list.
4. **Localisation.** Add `PriceType`, `Regular`, `PricingDate`, `PricingDateHelperText` and `AllCategories` to `ClientResources.{en,de,pl}.resx`. Reuse `GlobalResources["Outlet"]` and `GlobalResources["Category"]`.
5. **Filter bar** in `PricePreview.js`. Client, Product category, Price type and pricing date sit side by side above the search box.
   - **Passing filters:** `fetchPrices` takes the filters as arguments (a single filters object), the way it already takes `clientId`, rather than reading them from state. `setState` is asynchronous, so a handler that sets a filter and then fetches would otherwise send the old value.
   - **Product category:** a single-select MUI `Autocomplete` over `props.categories`, shaped like the Client picker (`isOptionEqualToValue={(option, value) => option.id === value.id}`, filtering by name), with `allCategoriesLabel` as its placeholder.
     - Like the search box, it is disabled until a Client is picked.
     - With no category chosen (the default, or after clearing), all categories are listed and `categoryId` is left out of the object passed to `QueryStringSerializer.serialize`.
     - A chosen category is sent as `categoryId`.
     - Clearing the Client keeps the chosen category, the same as it keeps the search term.
   - **Price type:** an MUI `Select` with Regular (default, sends `isOutlet=false`) and Outlet (sends `isOutlet=true`).
   - **Pricing date:** a `DatePicker` from `@mui/x-date-pickers` inside `LocalizationProvider` with `AdapterMoment`, as in `InventoryForm` (without `disablePast`, so any past or future date is allowed). In `@mui/x-date-pickers` v9, enable clearing via `slotProps={{ field: { clearable: true }, actionBar: { actions: ["clear"] }, textField: { ... } }}` (not a top-level `clearable` prop).
     - Keep two states: the field's own value, which may be half-typed, and the date the shown prices are for. Only the second goes into requests.
     - Guard `onChange` against partial keyboard input: skip the fetch when `context.validationError` (the second argument) is set, or when the date is neither `null` (cleared) nor a valid moment. `isValid()` alone is not enough: while the year is typed digit by digit, 0002, 0020 and 0202 are valid dates, and only the field's default `minDate` (1900-01-01) flags them.
     - Skip the fetch when the date equals the one already applied.
     - `PricePreviewPage` calls `LocaleHelper.setMomentLocale(props.locale)`, like the other pages with date fields. Without it the field uses the English MM/DD/YYYY order for every language, so in Polish "05.06.2026" is read as 6 May.
     - An empty date omits `pricingDate` from the object passed to `QueryStringSerializer.serialize`.
     - A valid chosen date is sent as `date.format("YYYY-MM-DD")`, the calendar date the user picked, with no timezone shift.
   - **Reloading:** changing the product category, the price type or the date fetches page 1 (`pageIndex: 1`, `page: 0`) again and keeps the search term, the same as changing the Client.
6. **Table.** Add a Category column (header `categoryLabel`) between SKU and Price. It shows `item.categoryName`, and the cell is empty when there is none.
7. **Unit tests** in `Giuru.UnitTests/Clients/PricePreview/`:
   - `PricePreviewPageTests`:
     - the view model carries the new labels;
     - `Categories` are requested with `leafOnly: true` and come back ordered by level, then name;
     - a null category list gives an empty `Categories`.
     - `PricePreviewModelBuilder` gains an `ICategoriesRepository` dependency, so the test's builder factory gets a substitute for it.
   - `PricePreviewServiceTests`:
     - `categoryId` reaches `GetProductsAsync`, and no category passes `null`;
     - `CategoryName` is mapped onto each item;
     - with prices hidden, the products repository still gets no calls when a category is given;
     - the existing `Received(1).GetProductsAsync(...)` assertions and `GetProductsAsync(default, ...)` setups take the new argument.
   - `PricePreviewApiControllerTests`: `categoryId` is passed through to the service, and the existing calls take the new parameter.
8. **Integration test.** Extend `Giuru.IntegrationTests/PricePreviewTests.cs`. Its products are created in `Products.Lamica.CategoryId`. Check that:
   - the unique SKU prefix plus that category still gives `Total == 2`, with a non-empty `categoryName` on both items;
   - the same prefix with a fresh `Guid.NewGuid()` category gives `Total == 0`.
9. **Manual check**, with the result in the PR description:
   - Outlet changes the prices of products that have an Outlet rule in Grula;
   - a past date before a known Grula price change shows the old price;
   - clearing the date goes back to the current price;
   - picking a category narrows the list to that category, and clearing it lists every category again;
   - the Category column shows each product's category name in en/de/pl;
   - paging and search keep the chosen filters.

## Release

No special order. Each PR can be released as soon as it is merged. Until PR 2, the endpoint exists but nothing links to it. Until PR 3, the page shows Regular prices at the current moment only, across all categories and without a Category column.
