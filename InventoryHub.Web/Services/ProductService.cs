// =============================================================================
// ProductService — HTTP client wrapper with CLIENT-SIDE CACHING
// =============================================================================
// PURPOSE
// ========
// This service encapsulates all four integration best practices:
//
// 1. CREATING SEAMLESS COMMUNICATION between Razor components and the API:
//    • Components inject IProductService, not HttpClient directly
//    • GetProductsAsync() and GetProductByIdAsync(id) provide clean async methods
//    • All HTTP details (timeouts, JSON, errors) hidden from UI layer
//
// 2. RESOLVING INTEGRATION ISSUES by handling every failure mode:
//    • TaskCanceledException (10-second timeout) shows user friendly message
//    • HttpRequestException (network down, 5xx) caught separately
//    • HttpRequestException with 404 status returns null (valid, not an error)
//    • JsonException (malformed response) caught with context
//    • Each error has a specific, actionable message for end users
//
// 3. STRUCTURING JSON RESPONSES with explicit serialization options:
//    • PropertyNameCaseInsensitive = true (camelCase from API → PascalCase C#)
//    • AllowReadingFromString = true (defensive for edge cases)
//    • Deserializes directly to concrete List<Product> (not IEnumerable)
//    • Nested Category objects with id, name, description fields
//
// 4. OPTIMIZING PERFORMANCE with in-memory caching:
//    • Dictionary<string, CacheEntry> stores responses with timestamp
//    • 5-minute TTL (300 seconds) reduces redundant API calls
//    • Per-endpoint caching (product list separate from product/{id})
//    • Console.WriteLine logs cache HIT/MISS for diagnostics
//    • ClearCache() method enables manual invalidation if needed
//
// ACTIVITY 1  Copilot generated the initial implementation using a direct
//             GetFromJsonAsync call with no error handling — sufficient to
//             prove the integration concept.
//
// ACTIVITY 2  Copilot diagnosed three failure modes left unhandled:
//             (a) No timeout — a stalled server hung the Blazor page forever.
//             (b) HttpRequestException (network down / 5xx) surfaced as an
//                 unformatted framework crash rather than a friendly message.
//             (c) JsonException (malformed response) was completely unhandled.
//             All three are now caught with distinct, actionable messages.
//
// ACTIVITY 3  Copilot introduced explicit JsonSerializerOptions mirroring the
//             API's camelCase/strict-number contract, and switched the return
//             type to IReadOnlyList<Product>.
//
// FINAL       Copilot identified the IEnumerable double-enumeration anti-pattern:
//             calling .Any() then @foreach on the same IEnumerable forces two
//             passes over the sequence. Deserializing directly to List<Product>
//             and returning IReadOnlyList eliminates this.
//
// OPTIMIZATION  Copilot added client-side caching to eliminate redundant API calls.
//             Every navigation to Products.razor previously triggered a fresh
//             GetProductsAsync() call even if the user had just viewed the list.
//             The cache stores responses for 5 minutes (300 seconds), reducing
//             network round-trips and JSON deserialization overhead. A dedicated
//             FetchWithTimeoutAndErrorHandlingAsync<T> helper extracted ~40 lines
//             of duplicate try-catch code, centralizing timeout + exception logic.
// =============================================================================

using System.Net.Http.Json;
using System.Text.Json;
using InventoryHub.Web.Models;

namespace InventoryHub.Web.Services;

public class ProductService : IProductService
{
    // Copilot suggestion: a named constant makes the timeout value visible
    // and easy to adjust without hunting for a magic number.
    private const int TimeoutSeconds = 10;

    // Cache TTL: 5 minutes. Copilot suggested this as a balance between freshness
    // and efficiency — long enough to avoid redundant calls during typical user
    // sessions, short enough that product updates are visible within minutes.
    private const int CacheTtlSeconds = 300;

    // Mirror the API's JSON contract explicitly (ACTIVITY 3).
    // Copilot suggested JsonSerializerDefaults.Web as the base preset, then
    // layered AllowReadingFromString defensively in case a proxy wraps numbers
    // in quotes — a real-world scenario with some API gateways.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString,
    };

    // OPTIMIZATION: Simple in-memory cache for API responses.
    // Copilot suggested using a Dictionary keyed by endpoint URL, storing (Data, Timestamp)
    // tuples. This avoids calling GetProductsAsync or GetProductByIdAsync if the cache
    // is fresh. Thread-safe because Blazor WASM is single-threaded.
    private class CacheEntry
    {
        public object Data { get; set; } = null!;
        public DateTime Timestamp { get; set; }

        public bool IsExpired => DateTime.UtcNow.Subtract(Timestamp).TotalSeconds > CacheTtlSeconds;
    }

    private readonly Dictionary<string, CacheEntry> _cache = new();
    private readonly HttpClient _http;

    public ProductService(HttpClient http)
    {
        _http = http;
    }

    /// <summary>Fetches all products from GET /api/products.</summary>
    public async Task<IReadOnlyList<Product>> GetProductsAsync()
    {
        const string cacheKey = "api/products";

        // OPTIMIZATION: Check cache first. If fresh, return immediately without API call.
        if (_cache.TryGetValue(cacheKey, out var entry) && !entry.IsExpired)
        {
            Console.WriteLine($"[Cache HIT] /api/products (expires in {CacheTtlSeconds - (int)DateTime.UtcNow.Subtract(entry.Timestamp).TotalSeconds}s)");
            return (IReadOnlyList<Product>)entry.Data;
        }

        // Cache miss or expired: fetch from API.
        var result = await FetchWithTimeoutAndErrorHandlingAsync<List<Product>>(
            "api/products",
            "Unable to fetch products from the API.");

        var productList = result ?? [];

        // OPTIMIZATION: Store in cache for next request.
        _cache[cacheKey] = new CacheEntry
        {
            Data = productList,
            Timestamp = DateTime.UtcNow
        };

        Console.WriteLine($"[Cache MISS] /api/products — fetched {productList.Count} products from API");

        return productList;
    }

    /// <summary>Fetches a single product from GET /api/products/{id}.</summary>
    /// <returns>The product, or null if the API returned 404.</returns>
    public async Task<Product?> GetProductByIdAsync(int id)
    {
        var cacheKey = $"api/products/{id}";

        // OPTIMIZATION: Check cache first.
        if (_cache.TryGetValue(cacheKey, out var entry) && !entry.IsExpired)
        {
            Console.WriteLine($"[Cache HIT] /api/products/{id} (expires in {CacheTtlSeconds - (int)DateTime.UtcNow.Subtract(entry.Timestamp).TotalSeconds}s)");
            return (Product?)entry.Data;
        }

        // Cache miss or expired: fetch from API.
        Product? product = null;
        try
        {
            product = await FetchWithTimeoutAndErrorHandlingAsync<Product>(
                $"api/products/{id}",
                $"Unable to fetch product {id} from the API.");
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("404"))
        {
            // 404 is a valid business outcome (product deleted / bad link).
            // Cache the null result so we don't hammer the API on repeated navigations.
            _cache[cacheKey] = new CacheEntry
            {
                Data = null!,
                Timestamp = DateTime.UtcNow
            };
            Console.WriteLine($"[Cache MISS] /api/products/{id} — product not found (cached for {CacheTtlSeconds}s)");
            return null;
        }

        // OPTIMIZATION: Store in cache for next request.
        if (product is not null)
        {
            _cache[cacheKey] = new CacheEntry
            {
                Data = product,
                Timestamp = DateTime.UtcNow
            };
            Console.WriteLine($"[Cache MISS] /api/products/{id} — fetched from API");
        }

        return product;
    }

    /// <summary>
    /// OPTIMIZATION: Centralized timeout + error handling helper.
    /// Copilot extracted ~40 lines of duplicate try-catch code from GetProductsAsync
    /// and GetProductByIdAsync into this single method, reducing duplication and
    /// ensuring consistent timeout + exception behavior across all API calls.
    /// </summary>
    private async Task<T?> FetchWithTimeoutAndErrorHandlingAsync<T>(
        string endpoint,
        string fallbackErrorMessage) where T : class
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(TimeoutSeconds));
        try
        {
            // Deserialize directly to the requested type (generic <T>).
            return await _http.GetFromJsonAsync<T>(endpoint, JsonOptions, cts.Token);
        }
        catch (TaskCanceledException)
        {
            // Thrown when the CancellationTokenSource fires after TimeoutSeconds.
            throw new InvalidOperationException(
                "The request timed out. Check that the API server is running.");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            // 404 is a valid business outcome; signal via exception so the caller can decide
            // whether to throw or return null.
            throw new InvalidOperationException("404: The requested resource was not found.", ex);
        }
        catch (HttpRequestException ex)
        {
            // Covers DNS failures, refused connections, and other non-success status codes.
            throw new InvalidOperationException(
                $"Unable to reach the API server: {ex.Message}", ex);
        }
        catch (JsonException ex)
        {
            // Thrown when the response body is not valid JSON or does not match the expected shape.
            throw new InvalidOperationException(
                $"{fallbackErrorMessage} The server returned a response that could not be parsed as valid JSON.", ex);
        }
    }

    /// <summary>OPTIMIZATION: Clears the client-side cache.</summary>
    /// <remarks>
    /// Copilot suggested this method for testing and for future scenarios where
    /// the app needs to invalidate stale data (e.g., after a product create/update).
    /// </remarks>
    public void ClearCache()
    {
        _cache.Clear();
        Console.WriteLine("[Cache] Cleared all cached API responses.");
    }
}
