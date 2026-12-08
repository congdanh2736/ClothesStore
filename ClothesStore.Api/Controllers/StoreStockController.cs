// [THÊM] dùng cho [Authorize] (phân quyền)
using Microsoft.AspNetCore.Authorization;
using ClothesStore.Api.Common;
using ClothesStore.Api.DTOs.StoreStock;
using ClothesStore.Api.Interface.Repositories;
using ClothesStore.Api.Interface.Services;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ClothesStore.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class StoreStockController : ControllerBase
    {
        private readonly IStoreStockService _service;
        private readonly IEmployeeRepository _employeeRepository;

        public StoreStockController(IStoreStockService service, IEmployeeRepository employeeRepository)
        {
            _service = service;
            _employeeRepository = employeeRepository;
        }

        // [THÊM] Phân quyền: chỉ Admin/Employee (trước đây ai cũng gọi được)
        [Authorize(Roles = RoleGroups.Staff)]
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            if (User.IsInRole(RoleGroups.Admin)) return Ok(await _service.GetAllAsync());
            var storeId = await GetEmployeeStoreIdAsync();
            return storeId.HasValue ? Ok(await _service.GetByStoreAsync(storeId.Value)) : Ok(Array.Empty<StoreStockDto>());
        }

        [Authorize(Roles = RoleGroups.Staff)]
        [HttpGet("my-store")]
        public async Task<IActionResult> GetMyStore()
        {
            var storeId = await GetEmployeeStoreIdAsync();
            return storeId.HasValue ? Ok(new { storeId }) : NotFound(new { message = "Nhân viên chưa được gán chi nhánh." });
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var storeStock = await _service.GetByIdAsync(id);
            if (storeStock is null) return NotFound();
            var employeeStoreId = await GetEmployeeStoreIdAsync();
            if (!User.IsInRole(RoleGroups.Admin) && (!employeeStoreId.HasValue || employeeStoreId.Value != storeStock.StoreId)) return Forbid();
            return Ok(storeStock);
        }

        // [THÊM] Xem tồn theo cửa hàng / theo biến thể, nhập - xuất kho ===== BẮT ĐẦU =====
        // [THÊM] Tồn kho của 1 cửa hàng
        [Authorize(Roles = RoleGroups.Staff)]
        [HttpGet("store/{storeId}")]
        public async Task<IActionResult> GetByStore(int storeId)
        {
            var employeeStoreId = await GetEmployeeStoreIdAsync();
            if (!User.IsInRole(RoleGroups.Admin) && (!employeeStoreId.HasValue || employeeStoreId.Value != storeId)) return Forbid();
            return Ok(await _service.GetByStoreAsync(storeId));
        }

        // [THÊM] Cửa hàng nào còn biến thể này (Click & Collect) - công khai cho khách
        [HttpGet("variant/{variantId}")]
        public async Task<IActionResult> GetByVariant(int variantId) => Ok(await _service.GetByVariantAsync(variantId));

        // [THÊM] Nhập kho (QuantityChange > 0) / xuất kho (QuantityChange < 0)
        [Authorize(Roles = RoleGroups.Staff)]
        [HttpPost("adjust")]
        public async Task<IActionResult> Adjust([FromBody] AdjustStockDto dto)
        {
            var employeeStoreId = await GetEmployeeStoreIdAsync();
            if (!User.IsInRole(RoleGroups.Admin) && (!employeeStoreId.HasValue || employeeStoreId.Value != dto.StoreId)) return Forbid();
            return Ok(await _service.AdjustAsync(dto));
        }
        // [THÊM] ===== KẾT THÚC =====

        // [THÊM] Phân quyền: chỉ Admin/Employee (trước đây ai cũng gọi được)
        [Authorize(Roles = RoleGroups.Admin)]
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateStoreStockDto dto)
        {
            var (success, error, data) = await _service.CreateAsync(dto);
            return success
                ? CreatedAtAction(nameof(GetById), new { id = data!.Id }, data)
                : BadRequest(new { message = error });
        }

        // [THÊM] Phân quyền: chỉ Admin/Employee (trước đây ai cũng gọi được)
        [Authorize(Roles = RoleGroups.Admin)]
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateStoreStockDto dto)
        {
            var (success, error) = await _service.UpdateAsync(id, dto);
            if (success) return NoContent();
            return error == "Không tìm thấy tồn kho cửa hàng."
                ? NotFound(new { message = error })
                : BadRequest(new { message = error });
        }

        // [THÊM] Phân quyền: chỉ Admin/Employee (trước đây ai cũng gọi được)
        [Authorize(Roles = RoleGroups.Admin)]
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
            => await _service.DeleteAsync(id) ? NoContent() : NotFound();

        private async Task<int?> GetEmployeeStoreIdAsync()
        {
            if (User.IsInRole(RoleGroups.Admin)) return null;
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId)) return null;
            return (await _employeeRepository.GetByApplicationUserIdAsync(userId))?.StoreId;
        }
    }
}
