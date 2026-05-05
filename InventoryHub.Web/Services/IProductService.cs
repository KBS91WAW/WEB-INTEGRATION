// =============================================================================
// IProductService — Service contract for product data access
// =============================================================================
// PURPOSE
// ========
// This interface abstracts HTTP communication behind a clean async contract,
// supporting all four integration best practices:
//
// 1. CREATING SEAMLESS COMMUNICATION:
//    • Razor components depend on IProductService, not HttpClient
//    • Async Task-based methods match Blazor lifecycle (OnInitializedAsync)
//    • Scoped DI injection makes the service available to all components
//
// 2. RESOLVING INTEGRATION ISSUES:
//    • GetProductByIdAsync returns Product? (nullable) for clean 404 handling
//    • Exceptions thrown by implementation are caught by components
//    • ClearCache() enables cache invalidation for testing / updates
//
// 3. STRUCTURING JSON RESPONSES:
//    • GetProductsAsync returns IReadOnlyList<Product> (immutable, O(1) count)
//    • Product model matches API's nested Category structure
//    • All JSON deserialization is abstracted within ProductService.cs
//
// 4. OPTIMIZING PERFORMANCE:
//    • Client-side caching implemented in ProductService (5-min TTL)
//    • ClearCache() method supports cache invalidation strategies
//    • Reduces redundant API calls and JSON deserialization overhead
// =============================================================================

using InventoryHub.Web.Models;

namespace InventoryHub.Web.Services;

public interface IProductService
{
    Task<IReadOnlyList<Product>> GetProductsAsync();
    Task<Product?> GetProductByIdAsync(int id);
    void ClearCache();  // OPTIMIZATION: Clear client-side cache for testing / manual refresh
}
