using Api.DTOs;
using Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin,SuperAdmin")]
[Route("api/v1/admin/catalog")]
public sealed class CatalogManagementController(ICatalogManagementService service) : ControllerBase
{
    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<ProductCategoryAdminDto>>> GetCategories(CancellationToken ct) =>
        Ok(await service.GetCategoriesAsync(ct));

    [HttpGet("categories/{id:int}")]
    public async Task<ActionResult<ProductCategoryAdminDto>> GetCategory(int id, CancellationToken ct)
    {
        var result = await service.GetCategoryAsync(id, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("categories")]
    public async Task<ActionResult<ProductCategoryAdminDto>> CreateCategory(ProductCategoryUpsertRequestDto request, CancellationToken ct)
    {
        try
        {
            var result = await service.CreateCategoryAsync(request, ct);
            return CreatedAtAction(nameof(GetCategory), new { id = result.Id }, result);
        }
        catch (ManagementResourceException e) { return ResourceProblem(e); }
    }

    [HttpPut("categories/{id:int}")]
    public async Task<ActionResult<ProductCategoryAdminDto>> UpdateCategory(int id, ProductCategoryUpsertRequestDto request, CancellationToken ct)
    {
        try
        {
            var result = await service.UpdateCategoryAsync(id, request, ct);
            return result is null ? NotFound() : Ok(result);
        }
        catch (ManagementResourceException e) { return ResourceProblem(e); }
    }

    [HttpDelete("categories/{id:int}")]
    public async Task<IActionResult> DeactivateCategory(int id, CancellationToken ct) =>
        await service.DeactivateCategoryAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("vat-rates")]
    public async Task<ActionResult<IReadOnlyList<VatRateDto>>> GetVatRates(CancellationToken ct) =>
        Ok(await service.GetVatRatesAsync(ct));

    [HttpGet("vat-rates/{id:int}")]
    public async Task<ActionResult<VatRateDto>> GetVatRate(int id, CancellationToken ct)
    {
        var result = await service.GetVatRateAsync(id, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("vat-rates")]
    public async Task<ActionResult<VatRateDto>> CreateVatRate(VatRateUpsertRequestDto request, CancellationToken ct)
    {
        try
        {
            var result = await service.CreateVatRateAsync(request, ct);
            return CreatedAtAction(nameof(GetVatRate), new { id = result.Id }, result);
        }
        catch (ManagementResourceException e) { return ResourceProblem(e); }
    }

    [HttpPut("vat-rates/{id:int}")]
    public async Task<ActionResult<VatRateDto>> UpdateVatRate(int id, VatRateUpsertRequestDto request, CancellationToken ct)
    {
        try
        {
            var result = await service.UpdateVatRateAsync(id, request, ct);
            return result is null ? NotFound() : Ok(result);
        }
        catch (ManagementResourceException e) { return ResourceProblem(e); }
    }

    [HttpDelete("vat-rates/{id:int}")]
    public async Task<IActionResult> DeactivateVatRate(int id, CancellationToken ct) =>
        await service.DeactivateVatRateAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("sales-units")]
    public async Task<ActionResult<IReadOnlyList<SalesUnitDto>>> GetSalesUnits(CancellationToken ct) =>
        Ok(await service.GetSalesUnitsAsync(ct));

    [HttpGet("sales-units/{id:int}")]
    public async Task<ActionResult<SalesUnitDto>> GetSalesUnit(int id, CancellationToken ct)
    {
        var result = await service.GetSalesUnitAsync(id, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("sales-units")]
    public async Task<ActionResult<SalesUnitDto>> CreateSalesUnit(SalesUnitUpsertRequestDto request, CancellationToken ct)
    {
        try
        {
            var result = await service.CreateSalesUnitAsync(request, ct);
            return CreatedAtAction(nameof(GetSalesUnit), new { id = result.Id }, result);
        }
        catch (ManagementResourceException e) { return ResourceProblem(e); }
    }

    [HttpPut("sales-units/{id:int}")]
    public async Task<ActionResult<SalesUnitDto>> UpdateSalesUnit(int id, SalesUnitUpsertRequestDto request, CancellationToken ct)
    {
        try
        {
            var result = await service.UpdateSalesUnitAsync(id, request, ct);
            return result is null ? NotFound() : Ok(result);
        }
        catch (ManagementResourceException e) { return ResourceProblem(e); }
    }

    [HttpDelete("sales-units/{id:int}")]
    public async Task<IActionResult> DeactivateSalesUnit(int id, CancellationToken ct) =>
        await service.DeactivateSalesUnitAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("products")]
    public async Task<ActionResult<IReadOnlyList<ProductAdminDto>>> GetProducts(CancellationToken ct) =>
        Ok(await service.GetProductsAsync(ct));

    [HttpGet("products/{id:int}")]
    public async Task<ActionResult<ProductAdminDto>> GetProduct(int id, CancellationToken ct)
    {
        var result = await service.GetProductAsync(id, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("products")]
    public async Task<ActionResult<ProductAdminDto>> CreateProduct(ProductUpsertRequestDto request, CancellationToken ct)
    {
        try
        {
            var result = await service.CreateProductAsync(request, ct);
            return CreatedAtAction(nameof(GetProduct), new { id = result.Id }, result);
        }
        catch (ManagementResourceException e) { return ResourceProblem(e); }
    }

    [HttpPut("products/{id:int}")]
    public async Task<ActionResult<ProductAdminDto>> UpdateProduct(int id, ProductUpsertRequestDto request, CancellationToken ct)
    {
        try
        {
            var result = await service.UpdateProductAsync(id, request, ct);
            return result is null ? NotFound() : Ok(result);
        }
        catch (ManagementResourceException e) { return ResourceProblem(e); }
    }

    [HttpDelete("products/{id:int}")]
    public async Task<IActionResult> DeactivateProduct(int id, CancellationToken ct) =>
        await service.DeactivateProductAsync(id, ct) ? NoContent() : NotFound();

    private ObjectResult ResourceProblem(ManagementResourceException exception) =>
        Problem(statusCode: exception.StatusCode, title: "Catalog management request failed", detail: exception.Message);
}
