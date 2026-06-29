using System;
using Microsoft.Xrm.Sdk;

namespace Zen.LoanManagement.Plugins
{
    /// <summary>
    /// Creates a Loan Disbursement record when a Loan Application is approved.
    /// </summary>
    public sealed class CHCLoanApplicationApprovalPlugin : IPlugin
    {
        private const string LoanApplicationEntityLogicalName = "loanapplication";
        private const string LoanDisbursementEntityLogicalName = "loandisbursement";
        private const string ApprovalStatusFieldLogicalName = "zen_applicationstatus";
        private const int ApprovedStatusValue = 123450002;
        private const string PreImageName = "PreImage";

        public void Execute(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            var tracingService = (ITracingService)serviceProvider.GetService(typeof(ITracingService));
            var executionContext = (IPluginExecutionContext)serviceProvider.GetService(typeof(IPluginExecutionContext));

            tracingService?.Trace("CHCLoanApplicationApprovalPlugin: Execution started.");

            if (executionContext == null)
            {
                throw new InvalidPluginExecutionException("Plugin execution context is not available.");
            }

            try
            {
                if (!string.Equals(executionContext.MessageName, "Update", StringComparison.OrdinalIgnoreCase))
                {
                    tracingService?.Trace($"CHCLoanApplicationApprovalPlugin: Message {executionContext.MessageName} is not supported. Skipping execution.");
                    return;
                }

                if (executionContext.Stage != 40)
                {
                    tracingService?.Trace($"CHCLoanApplicationApprovalPlugin: Stage {executionContext.Stage} is not supported. Expected Post-Operation (40). Skipping execution.");
                    return;
                }

                if (!executionContext.InputParameters.Contains("Target") || !(executionContext.InputParameters["Target"] is Entity target))
                {
                    tracingService?.Trace("CHCLoanApplicationApprovalPlugin: Target entity is missing from input parameters.");
                    return;
                }

                if (!string.Equals(target.LogicalName, LoanApplicationEntityLogicalName, StringComparison.OrdinalIgnoreCase))
                {
                    tracingService?.Trace($"CHCLoanApplicationApprovalPlugin: Entity {target.LogicalName} is not supported. Expected {LoanApplicationEntityLogicalName}.");
                    return;
                }

                if (!executionContext.PreEntityImages.Contains(PreImageName))
                {
                    tracingService?.Trace("CHCLoanApplicationApprovalPlugin: Pre-image is missing. Approval transition cannot be verified.");
                    return;
                }

                Entity preImage = executionContext.PreEntityImages[PreImageName];
                if (preImage == null)
                {
                    tracingService?.Trace("CHCLoanApplicationApprovalPlugin: Pre-image is null.");
                    return;
                }

                int previousStatus = GetOptionSetValue(preImage, ApprovalStatusFieldLogicalName, tracingService);
                int currentStatus = GetOptionSetValue(target, ApprovalStatusFieldLogicalName, tracingService);

                tracingService?.Trace($"CHCLoanApplicationApprovalPlugin: Previous status = {previousStatus}; Current status = {currentStatus}");

                if (previousStatus == ApprovedStatusValue || currentStatus != ApprovedStatusValue)
                {
                    tracingService?.Trace("CHCLoanApplicationApprovalPlugin: Record is not transitioning to the approved status. No disbursement will be created.");
                    return;
                }

                var organizationServiceFactory = (IOrganizationServiceFactory)serviceProvider.GetService(typeof(IOrganizationServiceFactory));
                if (organizationServiceFactory == null)
                {
                    throw new InvalidPluginExecutionException("IOrganizationServiceFactory is not available.");
                }

                IOrganizationService organizationService = organizationServiceFactory.CreateOrganizationService(executionContext.UserId);

                Entity disbursement = new Entity(LoanDisbursementEntityLogicalName);
                disbursement["name"] = $"Disbursement for Loan Application {target.Id.ToString().Substring(0, 8)}";

                Guid disbursementId = organizationService.Create(disbursement);

                tracingService?.Trace($"CHCLoanApplicationApprovalPlugin: Loan disbursement created with ID {disbursementId}");
            }
            catch (InvalidPluginExecutionException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new InvalidPluginExecutionException("An unexpected error occurred in CHCLoanApplicationApprovalPlugin.", ex);
            }
        }

        private static int GetOptionSetValue(Entity entity, string fieldName, ITracingService tracingService)
        {
            if (entity == null || !entity.Contains(fieldName))
            {
                return -1;
            }

            object fieldValue = entity[fieldName];

            if (fieldValue is OptionSetValue optionSetValue)
            {
                return optionSetValue.Value;
            }

            if (fieldValue is int intValue)
            {
                return intValue;
            }

            if (fieldValue is string stringValue && int.TryParse(stringValue, out int parsedValue))
            {
                return parsedValue;
            }

            tracingService?.Trace($"CHCLoanApplicationApprovalPlugin: Unsupported value type for field {fieldName}: {fieldValue?.GetType().Name}");
            return -1;
        }
    }
}
