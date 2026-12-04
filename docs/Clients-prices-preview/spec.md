# Spec: Clients Prices Preview

Vocabulary follows [CONTEXT.md](../../CONTEXT.md). The implementation plan and PR breakdown are in [plan.md](./plan.md).

## Problem Statement

Grula computes every price Giuru shows or stores, from Price Drivers taken from the product and from the Client. The Seller has no way to see those prices for a given Client without building a Basket on that Client's behalf, one product at a time. That makes it slow to answer a Client's question about a price. It is also slow to check that a Grula rule change has the intended effect, or to find products that Grula cannot price.

## Solution

A **Price Preview** page in the Seller portal, reached through a new "Price preview" tile.

The Seller:
- picks a Client;
- optionally switches the Price type from Regular to Outlet;
- optionally picks a pricing date;
- optionally narrows the list to one product category;
- gets a paged, searchable list of the Seller's product variants, with their category and the price Grula gives that Client.

The page is read-only. Nothing is stored and nothing is applied to a Basket.

The preview shows exactly what the Client would be priced. It uses the same Client data and Price Drivers as the Seller placing an order on the Client's behalf, and it obeys the same price-visibility rule. The amount shown is Grula's final price, which already includes every discount that follows from the Client's and the product's Price Drivers. No Discount Code is ever applied.

The feature exists only when Grula is configured.

## User Stories

### Access

1. As a Seller, I want a "Price preview" tile right after "Discount codes" in the Seller portal, so that I find it next to the other pricing tools.
2. As a Seller, I want a "Price preview" entry in the drawer menu's Orders group, after "Discount codes", so that I can reach it from any page.
3. As a Seller, I want the tile, the drawer entry, the page and its API to be absent (hidden, or 404) when Grula is not configured, so that I never open a preview that cannot show any price.
4. As a Seller user, I want to open the Price Preview without any extra role or permission, so that anyone who can use the Seller portal can answer a price question.
5. As a Seller, I want the Price Preview page in English, German and Polish like the rest of the Seller portal, so that every Seller user can work with it.

### Choosing what to preview

6. As a Seller, I want to pick one Client from a dropdown I can type into to filter by Client name, so that I can find a Client quickly even with many Clients.
7. As a Seller, I want no products to load until I have picked a Client, and a prompt asking me to select one, so that I never see a product list without prices and wonder why.
8. As a Seller, I want the product search box to be disabled until a Client is picked, so that the page makes clear the Client comes first.
9. As a Seller, I want a "Price type" dropdown with "Regular" and "Outlet", defaulting to "Regular", so that I can see the price the Client pays normally or when buying from the outlet.
10. As a Seller, I want the "Outlet" price type to price every listed product as an outlet purchase, whether or not it has outlet stock, so that I can check outlet pricing rules before stock arrives.
11. As a Seller, I want a date-only pricing date picker that accepts any past or future date, so that I can check what a Client paid on a given day or will pay after a scheduled price change.
12. As a Seller, I want an empty pricing date to mean "now", and to be the default, so that the common case needs no input.
13. As a Seller, I want an optional product category dropdown I can type into to filter by category name, empty by default and meaning all categories, so that I can narrow the list to the kind of product a Client is asking about. Like the search box, it is disabled until a Client is picked.
14. As a Seller, I want changing the Client, the product category, the price type or the pricing date to reload the list from page 1 while keeping my search term, so that I can compare the same products under different conditions.

### The product list

15. As a Seller, I want the list to contain all of the Seller's product variants, the same items the order form offers, so that I can see the price of every orderable item; variants carry their own Price Drivers and their prices differ. Primary products are not listed, because Grula never prices them.
16. As a Seller, I want to search the list by product name or SKU, so that I can find the product a Client is asking about.
17. As a Seller, I want the list paged like the other Seller lists, so that it stays fast with a large catalog.
18. As a Seller, I want each row to show the product image, name, SKU, category and price with its currency code, so that I can read the price without opening the product.
19. As a Seller, I want the price in the currency the Client is priced in (its preferred currency, otherwise the default), so that I see the same amount the Client sees.
20. As a Seller, I want a row Grula returns no price for to show "No price", so that I can spot products Grula cannot price. Because primary products are not listed, "No price" always means a product Grula cannot price.
21. As a Seller, I want the shown price to be Grula's final price for that Client, including the discounts that come from the Client's and the product's Price Drivers, so that the preview matches what the Client is charged.

### Price visibility

22. As a Seller, I want the preview to obey the same price-visibility rule as the rest of Giuru, so that it never shows a price the Client itself cannot see.
23. As a Seller, I want a clear "Prices are hidden for this Client" notice instead of prices when that rule hides prices for the selected Client, so that I can tell "hidden" apart from "Grula has no price".

## Implementation Decisions

### Gate
- The gate is the existing "Grula configured" setting (`IsGrulaConfigured`: access token plus a valid environment id). There is no new flag.
- With Grula off, the tile and the drawer entry are omitted, and the page and its API respond 404.

### Seller portal
- **Placement:** the tile goes right after "Discount codes" (Orders → Discount codes → Price preview). The drawer entry goes in the Orders group, after "Discount codes".
- **Area:** the page and its API live in the `Clients` area, next to Discount codes.
- **Client picker:** a single-select MUI `Autocomplete` filtering by Client name, with Clients preloaded the same way as the `OrderForm` Client picker.
- **Filter bar:** Client, Product category, Price type and pricing date sit together above the search box.
- **Product category:** a single-select MUI `Autocomplete` over the leaf categories (those with no subcategories), the same list the product form offers. A product belongs to exactly one leaf category, and the filter matches that category only.
- **Products listed:** variants only (products that have a primary product), the same filter as the Seller order form's product lookup. A primary product has no primary product SKU, so Grula is never asked to price it and it could only ever show "No price".
- **Paging and search:** the standard Seller catalog page sizes, and the existing product search by name or SKU.
- **Localisation:** en/de/pl.

### Pricing
- Prices go through the same path as the Seller order form's product lookup:
  - the Seller price-client resolver, which supplies the Client's currency, country, delivery zip code, extra packing and palette loading;
  - the shared product pricing service;
  - the shared price-product factory.
  This keeps the preview identical to what the Client is priced.
- **Price type:** Regular sends the Outlet Price Driver as "No", and Outlet sends it as "Yes", for every product on the page.
- **Discount Code:** none, ever. The resolver is called without a code.
- **Pricing date:**
  - an empty date prices at the current moment;
  - a chosen date is sent to Grula as the start of that day in UTC.
- **Grula calls:** prices are fetched for the current page only, in batches of at most 100. With the standard page sizes, a page needs a single batch.
- **Missing prices:** a product Grula cannot price, either because Price Drivers are missing or because the call fails, comes back with no price and is shown as "No price". No reason is given.
- **Price visibility:**
  - The existing visibility rule (prices restricted to listed Clients) applies unchanged.
  - The API response tells the page explicitly when prices are hidden for the selected Client, so that the page shows the notice rather than a column of "No price".

## Out of Scope

- Selecting or applying a Discount Code.
- Primary products, and a separate label for them. Grula never prices them; their variants are listed instead.
- Explaining why a product has no price (missing Price Drivers versus a Grula error).
- Stock and outlet quantities.
- Storing, exporting or printing a Price Preview.
- A time-of-day component in the pricing date.
- Filtering by a parent category (one that has subcategories), or by more than one category at once.
- Any new role or permission.
- Linking to the Price Preview from the Client page.
- Any Grula write.
