// [THÊM] dùng cho [Authorize] (phân quyền)
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using ClothesStore.Api.Common;
using ClothesStore.Api.DTOs.OrderItem;
using ClothesStore.Api.Interface.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClothesStore.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
// [THÊM] Phân quyền: bắt buộc đăng nhập (trước đây không cần token)
[Authorize]
public class OrderItemController : ControllerBase
{
    private readonly IOrderItemService _service;

    public OrderItemController(IOrderItemService service)
    {
        _service = service;
    }

    // [THÊM] Phân quyền: chỉ Admin/Employee (trước đây ai cũng gọi được)
    [Authorize(Roles = RoleGroups.Staff)]
    [HttpGet]
    public async Task<ActionResult<IEnumerable<OrderItemDTO>>> GetAll()
        => Ok(await _service.GetAllAsync());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderItemDTO>> GetById(int id)
    {
        var item = await _service.GetByIdAsync(id, GetCurrentUserId(), IsStaff());
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<OrderItemDTO>> Create(CreateOrderItemRequest request)
    {
        var (success, error, data) = await _service.CreateAsync(request, GetCurrentUserId(), IsStaff());
        if (!success)
            return error == "Không tìm thấy đơn hàng."
                ? NotFound(new { message = error })
                : BadRequest(new { message = error });

        return CreatedAtAction(nameof(GetById), new { id = data!.OrderItemId }, data);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateOrderItemRequest request)
    {
        var (success, error) = await _service.UpdateAsync(id, request, GetCurrentUserId(), IsStaff());
        if (!success)
            return error == "Không tìm thấy chi tiết đơn hàng."
                ? NotFound(new { message = error })
                : BadRequest(new { message = error });

        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var deleted = await _service.DeleteAsync(id, GetCurrentUserId(), IsStaff());
        return deleted ? NoContent() : NotFound();
    }

    private string GetCurrentUserId()
        => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    private bool IsStaff()
        => User.IsInRole(AppRole.Admin.ToString()) || User.IsInRole(AppRole.Employee.ToString());
}
