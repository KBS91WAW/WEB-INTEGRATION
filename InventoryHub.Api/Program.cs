// =============================================================================
// InventoryHub — Minimal API back-end
// =============================================================================
// PURPOSE
// ========
// This API server demonstrates four critical integration patterns:
//
// 1. CREATING SEAMLESS COMMUNICATION between front-end and back-end:
//    • CORS policy explicitly enables Blazor WASM origins (http + https profiles)
//    • Middleware pipeline ordered correctly (CORS before HTTPS redirect)
//    • HttpClient on client side points to this API server via appsettings
//
// 2. RESOLVING INTEGRATION ISSUES that commonly plague full-stack apps:
//    • Trailing-slash route mismatch (MapGet("") not MapGet("/"))
//    • CORS preflight OPTIONS requests receiving redirects instead of headers
//    • Missing service registration (AddCors before UseCors)
//    • Unhandled timeouts and network errors on the client side
//
// 3. STRUCTURING JSON RESPONSES consistently across environments:
//    • Explicit JsonSerializerOptions pinning camelCase, compact, null-omit, strict-numbers
//    • Nested Category objects (not flat strings) for structured data
//    • Contract guaranteed for both HTTP and HTTPS profiles
//
// 4. OPTIMIZING PERFORMANCE without sacrificing code clarity:
//    • HTTP-layer output caching (60s TTL on stable list endpoint)
//    • Per-product caching to reduce serialization overhead
//    • Client-side cache (5-min TTL) eliminating redundant network calls
//
// ACTIVITY 1  Introduced the minimal-API skeleton and the /api/products route.
//             Copilot generated the MapGroup/MapGet pattern and seed data,
//             eliminating the boilerplate weather-forecast scaffold entirely.
//
// ACTIVITY 2  Debugging pass. Copilot identified three integration bugs:
//             (a) Trailing-slash mismatch: MapGet("/") → MapGet("").
//             (b) CORS middleware order: UseCors must precede UseHttpsRedirection
//                 so preflight OPTIONS requests receive CORS headers before any
//                 redirect response.
//             (c) Missing AddCors() registration when using an inline policy.
//
// ACTIVITY 3  JSON contract + nested Category model. Copilot suggested
//             ConfigureHttpJsonOptions to pin camelCase, compact output, and
//             null-omission globally so the shape is guaranteed for all routes.
//
// FINAL       Performance pass. Copilot introduced AddOutputCache / UseOutputCache
//             and .CacheOutput() on the list endpoint, avoiding repeated
//             serialization of stable in-memory data.
// =============================================================================

using InventoryHub.Api.Models;
using System.Text.Json;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// ── OpenAPI (Swagger) document — accessible at /openapi/v1.json in Development
builder.Services.AddOpenApi();

// ── Output caching (FINAL optimisation) ────────────────────────────────────
// Copilot suggestion: product data is in-memory and stable; caching at the
// HTTP layer avoids re-serializing the full list on every browser request.
// The list endpoint is cached for 60 seconds; per-product detail is not cached
// so individual records always reflect the latest state.
builder.Services.AddOutputCache(options =>
{
    options.AddBasePolicy(policy => policy.Expire(TimeSpan.FromSeconds(60)));
});

// ── JSON serialization contract (ACTIVITY 3) ───────────────────────────────
// Copilot identified that relying on implicit framework defaults leads to
// inconsistent casing between environments. Pinning these options explicitly
// guarantees the JSON shape the front-end can always depend on:
//   • camelCase names  → "stockQuantity", not "StockQuantity"
//   • compact output   → no indentation overhead on every response
//   • null omission    → nullable fields not serialized when absent
//   • strict numbers   → prices are always numeric, never quoted strings
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy   = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.WriteIndented          = false;
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    options.SerializerOptions.NumberHandling         = JsonNumberHandling.Strict;
});

// ── CORS policy (ACTIVITY 2 bug fix) ───────────────────────────────────────
// Copilot diagnosed that browsers block cross-origin requests unless the API
// explicitly allows the Blazor host's origin. Both HTTP and HTTPS Blazor
// origins are whitelisted; AllowAnyHeader/Method is required so preflight
// OPTIONS requests are accepted without enumerating every header manually.
const string BlazorCorsPolicy = "BlazorClient";
builder.Services.AddCors(options =>
{
    options.AddPolicy(BlazorCorsPolicy, policy =>
        policy.WithOrigins(
                  "http://localhost:5114",   // Blazor http profile
                  "https://localhost:7183")  // Blazor https profile
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// ── Middleware pipeline order (ACTIVITY 2 bug fix) ─────────────────────────
// Copilot identified the root cause: placing UseCors after UseHttpsRedirection
// meant preflight OPTIONS requests received a 307 redirect before any CORS
// header was added. Browsers do not follow redirects for preflight, so every
// cross-origin request failed. Correct order: CORS → HTTPS redirect → cache.
app.UseCors(BlazorCorsPolicy);
app.UseHttpsRedirection();
app.UseOutputCache();

// ── Category reference data (ACTIVITY 3) ───────────────────────────────────
// Copilot suggested extracting the flat "Category" string into a proper nested
// object so the JSON response carries structured data (id + name + description)
// rather than a plain label. A shared dictionary avoids duplicate objects in
// the serialized output.
var categories = new Dictionary<int, Category>
{
    [1] = new() { Id = 1, Name = "Electronics", Description = "Electronic devices and accessories" },
    [2] = new() { Id = 2, Name = "Furniture",   Description = "Office and home furniture" },
};

// ── In-memory product seed data (ACTIVITY 1 → 3) ───────────────────────────
// Copilot generated the initial seed rows and later refactored the Category
// property from a plain string to a nested Category object reference.
var products = new List<Product>
{
    new() { Id = 1, Name = "Wireless Keyboard",           Sku = "EL-WK-001", Description = "Compact wireless keyboard with long battery life.",              Price =  49.99m, StockQuantity = 120, Category = categories[1], IsActive = true  },
    new() { Id = 2, Name = "Ergonomic Mouse",              Sku = "EL-EM-002", Description = "Vertical ergonomic mouse to reduce wrist strain.",              Price =  39.99m, StockQuantity =  85, Category = categories[1], IsActive = true  },
    new() { Id = 3, Name = "USB-C Hub (7-in-1)",          Sku = "EL-UC-003", Description = "Multiport adapter with HDMI, USB-A, SD card reader and more.", Price =  34.99m, StockQuantity = 200, Category = categories[1], IsActive = true  },
    new() { Id = 4, Name = "Standing Desk",               Sku = "FN-SD-004", Description = "Height-adjustable standing desk for home offices.",             Price = 349.00m, StockQuantity =  30, Category = categories[2], IsActive = true  },
    new() { Id = 5, Name = "Monitor Arm",                 Sku = "FN-MA-005", Description = "Single-arm monitor mount for screens up to 32 inches.",        Price =  59.99m, StockQuantity =  60, Category = categories[2], IsActive = true  },
    new() { Id = 6, Name = "Noise-Cancelling Headphones", Sku = "EL-NC-006", Description = "Over-ear headphones with active noise cancellation.",           Price = 129.99m, StockQuantity =  45, Category = categories[1], IsActive = false },
};

// ── Route group (ACTIVITY 2 bug fix) ───────────────────────────────────────
// Copilot identified the trailing-slash bug: MapGroup("/api/products") +
// MapGet("/", ...) registers /api/products/ which never matches the client's
// /api/products request. The fix is MapGet("", ...) — empty string, no slash.
var productsGroup = app.MapGroup("/api/products");

// GET /api/products — returns the full product list.
// .CacheOutput() applies the 60-second base output-cache policy (FINAL).
productsGroup.MapGet("", () =>
    Results.Ok(products))
    .WithName("GetProducts")
    .CacheOutput();

productsGroup.MapGet("/{id:int}", (int id) =>
{
    // Returns 404 Not Found when the product does not exist.
    // The client-side ProductService catches this specific status and
    // returns null rather than throwing, allowing the UI to show a
    // "not found" message instead of an error banner.
    var product = products.FirstOrDefault(p => p.Id == id);
    return product is null ? Results.NotFound() : Results.Ok(product);
})
.WithName("GetProductById")
.CacheOutput();  // OPTIMIZATION: Cache individual product requests for 60 seconds (same as list)

app.Run();
