using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using ClothesStore.Api.Common;

namespace ClothesStore.Api.Models
{
    public class PaymentTransaction
    {
        [Key]
        public int Id { get; set; }
        public int OrderId { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public string Status { get; set; } = PaymentStatus.Pending;

        // Mã giao dịch từ cổng thanh toán (Momo, VNPay...) dùng để đối soát
        public string? TransactionCode { get; set; }
        public DateTime? PaidAt { get; set; }

        //Navigation
        [ForeignKey("OrderId")]
        public Order? Order { get; set ;}
    }
}
