// [THÊM MỚI] Test case TC24, TC25, TC26 - Chatbot AI
// Chạy: Visual Studio -> Test -> Test Explorer -> Run All
using ClothesStore.Api.DTOs.Chatbot;
using ClothesStore.Api.Interface.Services;
using ClothesStore.Api.Models;
using ClothesStore.Api.Services.Chatbot;
using Microsoft.EntityFrameworkCore;
using Microsoft.ML;

namespace ClothesStore.Tests
{
    public class ChatbotTests
    {
        [Fact(DisplayName = "TC24 - Chatbot tư vấn size \"cao 1m70 nặng 65kg mặc size gì\"")]
        public async Task TC24_Chatbot_TuVanSize()
        {
            using var sp = TestHelper.BuildServices(withChatbotModel: true);
            SampleData.Create(sp.Db());

            var response = await sp.Get<IChatbotService>().AskAsync(new ChatRequestDto { Message = "cao 1m70 nặng 65kg mặc size gì" }, null);

            Assert.Equal(ChatIntents.TuVanSize, response.Intent);
            Assert.Contains("size L", response.Reply);         // 1m70 / 65kg nằm trong khoảng size L của bảng size
            Assert.Contains(response.Suggestions, s => s.Contains("size L"));   // nút gợi ý "Tìm áo thun cổ tròn size L"
        }

        [Fact(DisplayName = "TC25 - Chatbot hiểu câu không dấu, viết tắt \"shop co ma giam gia ko\"")]
        public async Task TC25_Chatbot_KhongDauVietTat()
        {
            using var sp = TestHelper.BuildServices(withChatbotModel: true);
            SampleData.Create(sp.Db());
            SampleData.AddPromotion(sp.Db(), "SALE10K", 10000m, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(7));

            var response = await sp.Get<IChatbotService>().AskAsync(new ChatRequestDto { Message = "shop co ma giam gia ko" }, null);

            Assert.Equal(ChatIntents.KhuyenMai, response.Intent);
            Assert.Contains("SALE10K", response.Reply);        // liệt kê mã đang chạy
        }

        [Fact(DisplayName = "TC26 - Admin gán nhãn câu sai rồi huấn luyện lại: thành công, mô hình mới hiểu đúng câu đó")]
        public void TC26_Chatbot_HuanLuyenLai()
        {
            var csv = TestHelper.IntentsCsvPath;
            Assert.True(File.Exists(csv), "Không tìm thấy ClothesStore.ChatbotTrainner/Data/intents.csv");

            // Câu admin gán nhãn lại (giống trang Hội thoại -> sửa nhãn -> thêm vào dữ liệu huấn luyện)
            const string cauHoi = "bên mình có chương trình tri ân thành viên tháng này không";
            var adminRow = new IntentInput { Text = TextNormalizer.ForModel(cauHoi), Label = ChatIntents.KhuyenMai };

            // Giống ChatbotTrainingRunner: dữ liệu gốc + câu admin nhân 3 (lấy 1/10 dữ liệu gốc cho test chạy nhanh)
            var rows = IntentModelTrainer.ReadCsv(csv).Where((_, i) => i % 10 == 0).ToList();
            for (var i = 0; i < 3; i++) rows.Add(adminRow);

            var modelPath = Path.Combine(Path.GetTempPath(), "clothesstore-test-" + Guid.NewGuid(), "intent-model.zip");
            var result = IntentModelTrainer.Train(rows, new List<IntentInput>(), modelPath);   // không ném lỗi = Succeeded

            Assert.True(File.Exists(modelPath));
            Assert.True(result.MicroAccuracy > 0.8, $"Độ chính xác quá thấp: {result.MicroAccuracy:P2}");

            // Nạp mô hình mới và hỏi lại đúng câu đó
            var ml = new MLContext();
            var model = ml.Model.Load(modelPath, out _);
            var engine = ml.Model.CreatePredictionEngine<IntentInput, IntentPrediction>(model);
            Assert.Equal(ChatIntents.KhuyenMai, engine.Predict(new IntentInput { Text = TextNormalizer.ForModel(cauHoi) }).PredictedLabel);

            Directory.Delete(Path.GetDirectoryName(modelPath)!, recursive: true);
        }
    }
}
