using FraudDetection.Api.Models;

namespace FraudDetection.Api.Services
{
    public class PaymentApprovalService
    {
        public void Evaluate(Transaction transaction)
        {
            // Reset approval decision
            transaction.IsOnHold = false;
            transaction.HoldReason = null;
            transaction.HoldCreatedAt = null;

            // Ensure score stays between 0 and 100
            transaction.RiskScore = Math.Clamp(
                transaction.RiskScore, 0, 100);

            // =========================
            // HIGH RISK - AUTOMATIC HOLD
            // =========================

            if (transaction.RiskScore >= 60 ||
                transaction.IsFraud)
            {
                transaction.ApprovalStatus = "On Hold";
                transaction.PaymentStatus = "On Hold";

                transaction.IsOnHold = true;

                transaction.ApprovalLevel = 3;
                transaction.RequiredApprovalRole = "Admin";

                transaction.HoldReason =
                    transaction.IsFraud
                    ? "Fraud detected. Admin review required."
                    : $"High risk score ({transaction.RiskScore}). Admin review required.";

                transaction.HoldCreatedAt = DateTime.UtcNow;

                return;
            }

            // =========================
            // MEDIUM RISK
            // =========================

            if (transaction.RiskScore >= 30)
            {
                transaction.ApprovalStatus = "Pending Approval";
                transaction.PaymentStatus = "Pending Approval";

                transaction.ApprovalLevel = 2;
                transaction.RequiredApprovalRole = "FinanceManager";

                transaction.HoldReason =
                    "Medium risk transaction. Finance Manager review required.";

                return;
            }

            // =========================
            // LOW RISK
            // AMOUNT-BASED APPROVAL
            // =========================

            if (transaction.Amount <= 10000)
            {
                transaction.ApprovalLevel = 1;
                transaction.RequiredApprovalRole = "Reviewer";
            }
            else if (transaction.Amount <= 50000)
            {
                transaction.ApprovalLevel = 2;
                transaction.RequiredApprovalRole = "FinanceManager";
            }
            else
            {
                transaction.ApprovalLevel = 3;
                transaction.RequiredApprovalRole = "Admin";
            }

            transaction.ApprovalStatus = "Pending Approval";
            transaction.PaymentStatus = "Pending Approval";
        }
    }
}