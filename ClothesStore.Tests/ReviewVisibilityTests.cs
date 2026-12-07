using ClothesStore.Api.Common;
using ClothesStore.Api.Interface.Services;
using ClothesStore.Api.Models;
using ClothesStore.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace ClothesStore.Tests;

public class ReviewVisibilityTests
{
    [Fact]
    public async Task CustomerCannotAccessAnotherCustomersCartOrWishlist()
    {
        using var services = TestHelper.BuildServices();
        var data = SampleData.Create(services.Db());
        await TestHelper.LinkCustomerToUserAsync(services, data);
        var otherCustomerId = data.Customer.Id + 1;

        await Assert.ThrowsAsync<ForbiddenException>(() => services.Get<ICartService>()
            .GetCartByCustomerAsync(otherCustomerId, TestHelper.UserId, isStaff: false));
        await Assert.ThrowsAsync<ForbiddenException>(() => services.Get<IWishlistService>()
            .GetByCustomerIdAsync(otherCustomerId, TestHelper.UserId, isStaff: false));
    }

    [Fact]
    public async Task HiddenReview_IsHiddenFromProductListButRemainsForAuthorAndRatingSummary_AndCanBeRestored()
    {
        using var services = TestHelper.BuildServices();
        var data = SampleData.Create(services.Db());
        await TestHelper.LinkCustomerToUserAsync(services, data);
        var review = new Review { CustomerId = data.Customer.Id, ProductId = data.Product.Id, Rating = 4, Comment = "Đánh giá" };
        services.Db().Reviews.Add(review);
        await services.Db().SaveChangesAsync();

        var service = services.Get<IReviewService>();
        Assert.True(await service.SetHiddenAsync(review.Id, true));

        Assert.Empty(await service.GetByProductIdAsync(data.Product.Id));
        var ownReviews = await service.GetByCustomerIdAsync(data.Customer.Id, TestHelper.UserId, isStaff: false);
        Assert.True(Assert.Single(ownReviews).IsHidden);
        var summary = await service.GetProductReviewSummaryAsync(data.Product.Id);
        Assert.Equal(1, summary.TotalReviews);
        Assert.Equal(4, summary.AverageRating);

        Assert.True(await service.SetHiddenAsync(review.Id, false));
        Assert.False(Assert.Single(await service.GetByProductIdAsync(data.Product.Id)).IsHidden);
    }

    [Fact]
    public async Task CustomerCannotReadOrDeleteAnotherCustomersReview()
    {
        using var services = TestHelper.BuildServices();
        var data = SampleData.Create(services.Db());
        var review = new Review { CustomerId = data.Customer.Id, ProductId = data.Product.Id, Rating = 5 };
        services.Db().Reviews.Add(review);
        await services.Db().SaveChangesAsync();
        var service = services.Get<IReviewService>();

        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetByCustomerIdAsync(data.Customer.Id, "different-user", isStaff: false));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.DeleteForUserAsync(review.Id, "different-user"));
        Assert.True(await services.Db().Reviews.AnyAsync(r => r.Id == review.Id));
    }

    [Fact]
    public async Task ReviewImageUploadStoresValidImageAndRejectsInvalidContent()
    {
        var root = Path.Combine(Path.GetTempPath(), "review-upload-" + Guid.NewGuid().ToString("N"));
        var environment = new Mock<IWebHostEnvironment>();
        environment.SetupGet(x => x.WebRootPath).Returns(root);
        environment.SetupGet(x => x.ContentRootPath).Returns(root);
        var storage = new ReviewImageStorageService(environment.Object);
        try
        {
            var image = new FormFile(new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 }), 0, 4, "files", "review.jpg");
            var urls = await storage.UploadAsync(new[] { image });
            Assert.StartsWith("/uploads/reviews/", Assert.Single(urls));
            Assert.Single(Directory.GetFiles(Path.Combine(root, "uploads", "reviews"), "*.jpg"));

            var invalid = new FormFile(new MemoryStream(new byte[] { 1, 2, 3, 4 }), 0, 4, "files", "fake.png");
            await Assert.ThrowsAsync<BusinessException>(() => storage.UploadAsync(new[] { invalid }));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }
}
