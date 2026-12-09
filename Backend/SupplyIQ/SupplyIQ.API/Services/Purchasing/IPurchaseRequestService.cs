using SupplyIQ.API.Common;
using SupplyIQ.API.DTOs.PurchaseRequests;

namespace SupplyIQ.API.Services;

public interface IPurchaseRequestService
{
    Task<ServiceResult<PagedResult<PurchaseRequestDto>>> GetPurchaseRequestsAsync(
        string? status = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default);

    Task<ServiceResult<PurchaseRequestDto>> GetPurchaseRequestByIdAsync(
        int purchaseRequestId,
        CancellationToken ct = default);

    Task<ServiceResult<PurchaseRequestDto>> CreatePurchaseRequestAsync(
        CreatePurchaseRequestDto dto,
        CancellationToken ct = default);

    Task<ServiceResult<PurchaseRequestDto>> SubmitPurchaseRequestAsync(
        int purchaseRequestId,
        CancellationToken ct = default);

    Task<ServiceResult<PurchaseRequestDto>> ApprovePurchaseRequestAsync(
        int purchaseRequestId,
        ApprovePurchaseRequestDto dto,
        CancellationToken ct = default);

    Task<ServiceResult<PurchaseRequestDto>> RejectPurchaseRequestAsync(
        int purchaseRequestId,
        RejectPurchaseRequestDto dto,
        CancellationToken ct = default);
}
