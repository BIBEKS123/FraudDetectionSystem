
using FraudDetection.Api.MLModels;
using Microsoft.ML;

namespace FraudDetection.Api.Services
{
    public class FraudMLService
    {
        private readonly MLContext _mlContext;
        private readonly ITransformer _model;
        private readonly ILogger<FraudMLService> _logger;

        public FraudMLService(
            IWebHostEnvironment environment,
            ILogger<FraudMLService> logger)
        {
            _logger = logger;

            _logger.LogInformation("DEBUG 1: ML service initializing");

            _mlContext = new MLContext(seed: 42);

            string dataPath = Path.Combine(
                environment.ContentRootPath,
                "Data",
                "fraud-training-data.csv"
            );

            _logger.LogInformation(
                "DEBUG 2: CSV Path = {Path}", dataPath
            );

            if (!File.Exists(dataPath))
            {
                throw new FileNotFoundException(
                    "Training CSV file not found.",
                    dataPath
                );
            }

            _logger.LogInformation("DEBUG 3: Loading CSV data");

            IDataView trainingData =
                _mlContext.Data.LoadFromTextFile<FraudPredictionInput>(
                    dataPath,
                    hasHeader: true,
                    separatorChar: ','
                );

            _logger.LogInformation("DEBUG 4: CSV loaded");

            var rows = _mlContext.Data
                .CreateEnumerable<FraudPredictionInput>(
                    trainingData,
                    reuseRowObject: false
                )
                .ToList();

            _logger.LogInformation(
                "DEBUG 5: Total training rows = {Count}",
                rows.Count
            );

            if (rows.Count < 2)
            {
                throw new Exception(
                    "Training data must contain at least 2 rows."
                );
            }

            _logger.LogInformation("DEBUG 6: Creating ML pipeline");


            var pipeline = _mlContext.Transforms
                .NormalizeMinMax(
                    "AmountNormalized",
                    nameof(FraudPredictionInput.Amount)
                )
                .Append(
                    _mlContext.Transforms.Categorical.OneHotHashEncoding(
                        "TransactionTypeEncoded",
                        nameof(FraudPredictionInput.TransactionType)
                    )
                )
                .Append(
                    _mlContext.Transforms.Categorical.OneHotHashEncoding(
                        "LocationEncoded",
                        nameof(FraudPredictionInput.Location)
                    )
                )
                .Append(
                    _mlContext.Transforms.Categorical.OneHotHashEncoding(
                        "DeviceTypeEncoded",
                        nameof(FraudPredictionInput.DeviceType)
                    )
                )
                .Append(
                    _mlContext.Transforms.Concatenate(
                        "Features",
                        "AmountNormalized",
                        "TransactionTypeEncoded",
                        "LocationEncoded",
                        "DeviceTypeEncoded"
                    )
                )
                .Append(
                    _mlContext.BinaryClassification.Trainers
                        .SdcaLogisticRegression(
                            labelColumnName: nameof(FraudPredictionInput.IsFraud),
                            featureColumnName: "Features"
                        )
                );


            _logger.LogInformation("DEBUG 7: Starting model training");

            try
            {
                _model = pipeline.Fit(trainingData);

                _logger.LogInformation(
                    "DEBUG 8: Model training completed successfully"
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "ML TRAINING ERROR: {Message}",
                    ex.Message
                );

                throw;
            }
        }

        public FraudPredictionOutput Predict(
            FraudPredictionInput input)
        {
            _logger.LogInformation(
                "DEBUG 9: Prediction started"
            );

            var predictionEngine =
                _mlContext.Model.CreatePredictionEngine<
                    FraudPredictionInput,
                    FraudPredictionOutput
                >(_model);

            var result = predictionEngine.Predict(input);

            _logger.LogInformation(
                "DEBUG 10: Prediction completed"
            );

            return result;
        }
    }
}
