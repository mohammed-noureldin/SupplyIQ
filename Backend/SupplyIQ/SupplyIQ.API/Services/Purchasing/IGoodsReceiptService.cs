using SupplyIQ.API.Common;
using SupplyIQ.API.DTOs.GoodsReceipts;

namespace SupplyIQ.API.Services;

public interface IGoodsReceiptService
{
    Task<ServiceResult<PagedResult<GoodsReceiptDto>>> GetGoodsReceiptsAsync(
        int? purchaseOrderId = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default);

    Task<ServiceResult<GoodsReceiptDto>> GetGoodsReceiptByIdAsync(
        int goodsReceiptId,
        CancellationToken ct = default);

    Task<ServiceResult<GoodsReceiptDto>> CreateGoodsReceiptAsync(
        CreateGoodsReceiptDto dto,
        CancellationToken ct = default);
}
