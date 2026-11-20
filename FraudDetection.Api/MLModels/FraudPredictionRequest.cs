namespace FraudDetection.Api.MLModels
{
    public class FraudPredictionRequest
    {
        public float Amount { get; set; }

        public string TransactionType { get; set; } = "";

        public string Location { get; set; } = "";

        public string DeviceType { get; set; } = "";
    }
}
