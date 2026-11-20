using Microsoft.ML.Data;

namespace FraudDetection.Api.MLModels
{
    public class FraudPredictionOutput
    {
        [ColumnName("PredictedLabel")]
        public bool PredictedIsFraud { get; set; }

        public float Probability { get; set; }

        public float Score { get; set; }
    }
}
