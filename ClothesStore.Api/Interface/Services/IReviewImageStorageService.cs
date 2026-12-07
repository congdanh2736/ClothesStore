using Microsoft.AspNetCore.Http;

namespace ClothesStore.Api.Interface.Services
{
    public interface IReviewImageStorageService
    {
        Task<IReadOnlyList<string>> UploadAsync(IReadOnlyList<IFormFile> files, CancellationToken cancellationToken = default);
    }
}
