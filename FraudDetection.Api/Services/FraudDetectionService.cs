
using FraudDetection.Api.Models;
using System;
using System.Collections.Generic;

namespace FraudDetection.Api.Services
{
    public class FraudDetectionService
    {
        public void Analyze(
            Transaction transaction,
            float? mlProbability = null,
            bool mlPredictedFraud = false)
        {
            int ruleScore = 0;
            var reasons = new List<string>();

            // Rule 1: High transaction amount
            if (transaction.Amount >= 50000)
            {
                ruleScore += 40;
                reasons.Add("High transaction amount");
            }

            // Rule 2: Unknown device
            if (string.Equals(
                transaction.DeviceType?.Trim(),
                "Unknown",
                StringComparison.OrdinalIgnoreCase))
            {
                ruleScore += 30;
                reasons.Add("Unknown device");
            }

            // Rule 3: Unknown location
            if (string.Equals(
                transaction.Location?.Trim(),
                "Unknown",
                StringComparison.OrdinalIgnoreCase))
            {
                ruleScore += 20;
                reasons.Add("Unknown location");
            }

            // Combine rule-based score and ML probability.
            int mlScore = 0;

            if (mlProbability.HasValue &&
                !float.IsNaN(mlProbability.Value) &&
                !float.IsInfinity(mlProbability.Value))
            {
                float probability = Math.Clamp(
                    mlProbability.Value, 0f, 1f);

                mlScore = (int)Math.Round(probability * 100);
            }

            // Use the higher score so either system can flag risk.
            int finalScore = Math.Max(ruleScore, mlScore);

            bool fraudDetected =
                mlPredictedFraud ||
                mlScore >= 45 ||
                ruleScore >= 60;

            // Fraud detection always receives High Risk classification.
            if (fraudDetected)
            {
                finalScore = Math.Max(finalScore, 70);

                if (mlPredictedFraud || mlScore >= 45)
                    reasons.Add("ML model flagged suspicious activity");

                if (ruleScore >= 60)
                    reasons.Add("Rule-based fraud threshold exceeded");
            }

            transaction.RiskScore = Math.Clamp(finalScore, 0, 100);
            transaction.IsFraud = fraudDetected;

            transaction.RiskLevel =
                transaction.RiskScore >= 70 ? "High" :
                transaction.RiskScore >= 40 ? "Medium" :
                "Low";

            transaction.FraudReason = reasons.Count == 0
                ? "No suspicious activity detected"
                : string.Join(", ", reasons.Distinct());
        }
    }
}
