// =============================================================================
// InventoryHub — Blazor WebAssembly front-end startup
// =============================================================================
// PURPOSE
// ========
// This front-end entry point establishes the four integration patterns:
//
// 1. CREATING SEAMLESS COMMUNICATION with the back-end API:
//    • HttpClient registered with dynamic BaseAddress from configuration
//    • IProductService abstraction hides HTTP details from components
//    • Scoped DI lifetime ensures consistent service instance per page load
//
// 2. RESOLVING INTEGRATION ISSUES by reading config, not hardcoding URLs:
//    • ApiBaseUrl comes from appsettings.json (environment-specific)
//    • Development profile uses http://localhost:5211 (no certificate needed)
//    • Production profile uses https://localhost:7108
//    • Throws early if config is missing (fail-fast validation)
//
// 3. STRUCTURING JSON RESPONSES via the service layer:
//    • ProductService.cs handles camelCase → PascalCase mapping
//    • JsonSerializerOptions on client matches API contract
//    • Nested Category objects deserialized correctly
//
// 4. OPTIMIZING PERFORMANCE with client-side caching:
//    • ProductService implements 5-minute in-memory cache
//    • Reduces redundant API calls during typical user sessions
//    • Console logging tracks cache HIT/MISS for diagnostics
//
// ACTIVITY 1  Copilot scaffolded the Blazor WASM host and registered a basic
//             HttpClient pointed at the Blazor app's own origin.
//
// ACTIVITY 2  Integration bug: the HttpClient was still pointing at the Blazor
//             host rather than the API server. Copilot refactored Program.cs to
//             read ApiBaseUrl from configuration so the target can differ per
//             environment without changing code.
//
// ACTIVITY 3  Copilot introduced IProductService / ProductService and registered
//             them here as scoped dependencies, separating HTTP concerns from
//             the Razor component layer.
//
// FINAL       A wwwroot/appsettings.Development.json overlay was added so the
//             HTTP (non-TLS) API port is used automatically in Development,
//             removing the need for a dev certificate during local runs.
// =============================================================================

using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using InventoryHub.Web;
using InventoryHub.Web.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// ── HttpClient pointing at the API server (ACTIVITY 2) ─────────────────────
// Copilot moved BaseAddress out of Program.cs and into configuration so the
// API URL is environment-specific:
//   • wwwroot/appsettings.json          → https://localhost:7108 (https/prod)
//   • wwwroot/appsettings.Development.json → http://localhost:5211 (http/dev)
// Blazor WASM loads both and the Development file takes precedence in dev mode.
var apiBaseUrl = builder.Configuration["ApiBaseUrl"]
    ?? throw new InvalidOperationException("ApiBaseUrl is not configured in appsettings.json.");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(apiBaseUrl) });

// ── Service layer (ACTIVITY 3 / FINAL) ─────────────────────────────────────
// Copilot suggested extracting all HTTP + JSON concerns into IProductService so
// Razor components depend on an abstraction rather than HttpClient directly.
// This makes error handling, retries, and caching transparent to the UI.
builder.Services.AddScoped<IProductService, ProductService>();

await builder.Build().RunAsync();
