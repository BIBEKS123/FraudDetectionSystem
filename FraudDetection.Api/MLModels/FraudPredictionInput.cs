using Microsoft.ML.Data;

namespace FraudDetection.Api.MLModels
{
    public class FraudPredictionInput
    {
        [LoadColumn(0)]
        public float Amount { get; set; }

        [LoadColumn(1)]
        public string TransactionType { get; set; } = "";

        [LoadColumn(2)]
        public string Location { get; set; } = "";

        [LoadColumn(3)]
        public string DeviceType { get; set; } = "";

        [LoadColumn(4)]
        public bool IsFraud { get; set; }
    }
}