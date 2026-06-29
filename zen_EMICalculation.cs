using System;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace D365PluginArchitect.Plugins
{
    /// <summary>
    /// Automatically calculates the EMI (Equated Monthly Installment) Amount on Loan Disbursement Create and Update.
    /// EMI is calculated using the formula: EMI = P * [r(1+r)^n] / [(1+r)^n - 1]
    /// Where: P = Principal, r = Monthly Interest Rate, n = Number of Months
    /// 
    /// CRITICAL FIX: On Update operations, the PreOperation targetEntity contains ONLY the attributes being changed.
    /// Missing fields are retrieved from the database using OrganizationService to ensure complete calculation.
    /// </summary>
    public sealed class LoanDisbursementEMICalculationPlugin : IPlugin
    {
        private const string LoanDisbursementEntityLogicalName = "zen_loandisbursement";
        private const string ApprovedLoanAmountFieldLogicalName = "zen_approvedloanamount";
        private const string InterestRateFieldLogicalName = "zen_interestrate";
        private const string LoanTenureYearsFieldLogicalName = "zen_loantenureyears";
        private const string EMIAmountFieldLogicalName = "zen_emiamount";
        private const int EMIRoundingDecimalPlaces = 2;

        /// <summary>
        /// Entry point for the plugin execution.
        /// </summary>
        /// <param name="serviceProvider">Service provider from the Dynamics 365 runtime.</param>
        public void Execute(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            var tracingService = (ITracingService)serviceProvider.GetService(typeof(ITracingService));
            var pluginExecutionContext = (IPluginExecutionContext)serviceProvider.GetService(typeof(IPluginExecutionContext));
            
            // FIX: Obtain IOrganizationServiceFactory and create IOrganizationService properly
            // Direct retrieval of IOrganizationService can be null in some scenarios
            IOrganizationService organizationService = null;

            tracingService?.Trace("LoanDisbursementEMICalculationPlugin: Execution started.");

            try
            {
                if (pluginExecutionContext == null)
                {
                    throw new InvalidPluginExecutionException("Plugin execution context is not available.");
                }

                // CRITICAL: Initialize IOrganizationService using the proper factory pattern
                // This ensures the service is available regardless of plugin execution context
                tracingService?.Trace("LoanDisbursementEMICalculationPlugin: Initializing IOrganizationService...");
                
                var organizationServiceFactory = (IOrganizationServiceFactory)serviceProvider.GetService(typeof(IOrganizationServiceFactory));
                if (organizationServiceFactory == null)
                {
                    tracingService?.Trace("LoanDisbursementEMICalculationPlugin: CRITICAL ERROR - IOrganizationServiceFactory is null. Cannot retrieve from database.");
                    throw new InvalidPluginExecutionException("IOrganizationServiceFactory service is not available from serviceProvider.");
                }
                tracingService?.Trace("LoanDisbursementEMICalculationPlugin: IOrganizationServiceFactory obtained successfully.");
                
                // Create service using the factory and plugin execution context user
                organizationService = organizationServiceFactory.CreateOrganizationService(pluginExecutionContext.UserId);
                if (organizationService == null)
                {
                    tracingService?.Trace("LoanDisbursementEMICalculationPlugin: CRITICAL ERROR - IOrganizationService creation failed. Service is null.");
                    throw new InvalidPluginExecutionException("Failed to create IOrganizationService from factory.");
                }
                tracingService?.Trace("LoanDisbursementEMICalculationPlugin: IOrganizationService created successfully.");

                // Check if the message is Create or Update
                bool isCreate = string.Equals(pluginExecutionContext.MessageName, "Create", StringComparison.OrdinalIgnoreCase);
                bool isUpdate = string.Equals(pluginExecutionContext.MessageName, "Update", StringComparison.OrdinalIgnoreCase);

                if (!isCreate && !isUpdate)
                {
                    tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Skipping because message is {pluginExecutionContext.MessageName}.");
                    return;
                }

                // Check if execution stage is PreOperation (stage 20)
                if (pluginExecutionContext.Stage != 20)
                {
                    tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Skipping because execution stage is {pluginExecutionContext.Stage}, expected 20 (PreOperation).");
                    return;
                }

                // Get the target entity from input parameters
                if (!pluginExecutionContext.InputParameters.Contains("Target") || !(pluginExecutionContext.InputParameters["Target"] is Entity targetEntity))
                {
                    tracingService?.Trace("LoanDisbursementEMICalculationPlugin: Target entity not found in input parameters.");
                    return;
                }

                // Verify this is the Loan Disbursement entity
                if (!string.Equals(targetEntity.LogicalName, LoanDisbursementEntityLogicalName, StringComparison.OrdinalIgnoreCase))
                {
                    tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Skipping because entity is {targetEntity.LogicalName}, expected {LoanDisbursementEntityLogicalName}.");
                    return;
                }

                tracingService?.Trace("LoanDisbursementEMICalculationPlugin: Entity and message validation passed.");

                // Extract required field values from targetEntity
                decimal approvedLoanAmount = GetMoneyFieldValue(targetEntity, ApprovedLoanAmountFieldLogicalName, tracingService);
                decimal interestRate = GetDecimalFieldValue(targetEntity, InterestRateFieldLogicalName, tracingService);
                int loanTenureYears = GetIntFieldValue(targetEntity, LoanTenureYearsFieldLogicalName, tracingService);

                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Initial field extraction - ApprovedLoanAmount={approvedLoanAmount}, InterestRate={interestRate}%, LoanTenureYears={loanTenureYears}");

                // FIX: CRITICAL BUG - On Update, PreOperation targetEntity contains ONLY the attributes being changed.
                // If user updates only Interest Rate, Approved Loan Amount and Loan Tenure will be 0 (missing from targetEntity).
                // The validation would fail, causing plugin to exit early without calculating EMI.
                // Solution: For Update operations, retrieve missing fields from the database.
                if (isUpdate)
                {
                    tracingService?.Trace("LoanDisbursementEMICalculationPlugin: Update operation detected. Checking for missing fields...");
                    
                    bool needsFullEntityRetrieval = approvedLoanAmount == 0 || interestRate == 0 || loanTenureYears == 0;
                    
                    if (needsFullEntityRetrieval)
                    {
                        tracingService?.Trace("LoanDisbursementEMICalculationPlugin: Missing fields detected on Update. Retrieving full entity from database...");
                        
                        try
                        {
                            // Validate that targetEntity has a valid Id before attempting retrieval
                            if (targetEntity.Id == Guid.Empty)
                            {
                                tracingService?.Trace("LoanDisbursementEMICalculationPlugin: CRITICAL ERROR - targetEntity.Id is empty/invalid. Cannot retrieve from database.");
                                throw new InvalidPluginExecutionException("Target entity has an invalid ID. Cannot retrieve record from database.");
                            }
                            tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Target entity ID: {targetEntity.Id}");

                            // Prepare ColumnSet with all required fields including EMIAmount for complete record info
                            ColumnSet columns = new ColumnSet(
                                ApprovedLoanAmountFieldLogicalName, 
                                InterestRateFieldLogicalName, 
                                LoanTenureYearsFieldLogicalName,
                                EMIAmountFieldLogicalName); // Also retrieve EMIAmount to preserve existing value
                            tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: ColumnSet prepared with fields: {string.Join(", ", ApprovedLoanAmountFieldLogicalName, InterestRateFieldLogicalName, LoanTenureYearsFieldLogicalName, EMIAmountFieldLogicalName)}");

                            // CRITICAL: Execute Retrieve with extensive tracing
                            tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Calling organizationService.Retrieve() - Entity: {LoanDisbursementEntityLogicalName}, ID: {targetEntity.Id}");
                            Entity fullEntity = organizationService.Retrieve(
                                LoanDisbursementEntityLogicalName,
                                targetEntity.Id,
                                columns);
                            tracingService?.Trace("LoanDisbursementEMICalculationPlugin: organizationService.Retrieve() completed.");

                            // CRITICAL: Verify retrieved entity is not null
                            if (fullEntity == null)
                            {
                                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: CRITICAL ERROR - Retrieved entity is NULL. Record with ID {targetEntity.Id} may not exist or user lacks permissions.");
                                throw new InvalidPluginExecutionException($"Failed to retrieve {LoanDisbursementEntityLogicalName} record from database. The record may not exist or you may not have sufficient permissions.");
                            }
                            tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Retrieved entity is valid. Logical name: {fullEntity.LogicalName}");

                            // Merge database values for fields that are missing from targetEntity (not being updated)
                            // Check ApprovedLoanAmount
                            if (approvedLoanAmount == 0 && fullEntity.Contains(ApprovedLoanAmountFieldLogicalName))
                            {
                                object loanAmountValue = fullEntity[ApprovedLoanAmountFieldLogicalName];
                                if (loanAmountValue != null)
                                {
                                    approvedLoanAmount = GetMoneyFieldValue(fullEntity, ApprovedLoanAmountFieldLogicalName, tracingService);
                                    tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Successfully retrieved ApprovedLoanAmount from database: {approvedLoanAmount}");
                                }
                                else
                                {
                                    tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: WARNING - {ApprovedLoanAmountFieldLogicalName} attribute exists but value is null.");
                                }
                            }
                            else if (approvedLoanAmount == 0)
                            {
                                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: WARNING - {ApprovedLoanAmountFieldLogicalName} not found in retrieved entity.");
                            }

                            // Check InterestRate
                            if (interestRate == 0 && fullEntity.Contains(InterestRateFieldLogicalName))
                            {
                                object rateValue = fullEntity[InterestRateFieldLogicalName];
                                if (rateValue != null)
                                {
                                    interestRate = GetDecimalFieldValue(fullEntity, InterestRateFieldLogicalName, tracingService);
                                    tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Successfully retrieved InterestRate from database: {interestRate}%");
                                }
                                else
                                {
                                    tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: WARNING - {InterestRateFieldLogicalName} attribute exists but value is null.");
                                }
                            }
                            else if (interestRate == 0)
                            {
                                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: WARNING - {InterestRateFieldLogicalName} not found in retrieved entity.");
                            }

                            // Check LoanTenureYears
                            if (loanTenureYears == 0 && fullEntity.Contains(LoanTenureYearsFieldLogicalName))
                            {
                                object tenureValue = fullEntity[LoanTenureYearsFieldLogicalName];
                                if (tenureValue != null)
                                {
                                    loanTenureYears = GetIntFieldValue(fullEntity, LoanTenureYearsFieldLogicalName, tracingService);
                                    tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Successfully retrieved LoanTenureYears from database: {loanTenureYears}");
                                }
                                else
                                {
                                    tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: WARNING - {LoanTenureYearsFieldLogicalName} attribute exists but value is null.");
                                }
                            }
                            else if (loanTenureYears == 0)
                            {
                                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: WARNING - {LoanTenureYearsFieldLogicalName} not found in retrieved entity.");
                            }

                            tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: After database merge - ApprovedLoanAmount={approvedLoanAmount}, InterestRate={interestRate}%, LoanTenureYears={loanTenureYears}");
                        }
                        catch (Exception ex)
                        {
                            tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Exception during database retrieval: {ex.GetType().Name} - {ex.Message}");
                            tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Stack trace: {ex.StackTrace}");
                            throw new InvalidPluginExecutionException("Failed to retrieve required fields from database for EMI calculation.", ex);
                        }
                    }
                }

                // Validate that all required fields have valid values for calculation
                if (approvedLoanAmount <= 0)
                {
                    tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Validation failed - ApprovedLoanAmount is invalid: {approvedLoanAmount}. EMI calculation skipped.");
                    return;
                }

                if (interestRate < 0)
                {
                    tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Validation failed - InterestRate is negative: {interestRate}%. EMI calculation skipped.");
                    return;
                }

                if (loanTenureYears <= 0)
                {
                    tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Validation failed - LoanTenureYears is invalid: {loanTenureYears}. EMI calculation skipped.");
                    return;
                }

                tracingService?.Trace("LoanDisbursementEMICalculationPlugin: All field validations passed. Proceeding with EMI calculation...");

                // Calculate EMI
                decimal emiAmount = CalculateEMI(approvedLoanAmount, interestRate, loanTenureYears, tracingService);
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: EMI calculation complete. Calculated EMI Amount={emiAmount}");

                // Set the EMI Amount field on the target entity (this populates the field in the database after save)
                targetEntity[EMIAmountFieldLogicalName] = new Money(emiAmount);
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Successfully set {EMIAmountFieldLogicalName}={emiAmount} on targetEntity");
                tracingService?.Trace("LoanDisbursementEMICalculationPlugin: EMI Amount will be saved to database on PreOperation completion.");
            }
            catch (Exception ex)
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Unexpected exception: {ex.Message}\n{ex.StackTrace}");
                throw new InvalidPluginExecutionException("An error occurred while calculating the EMI Amount.", ex);
            }
        }

        /// <summary>
        /// Calculates the EMI using the standard formula: EMI = P * [r(1+r)^n] / [(1+r)^n - 1]
        /// </summary>
        /// <param name="principalAmount">The approved loan amount (principal).</param>
        /// <param name="annualInterestRate">The annual interest rate as a percentage.</param>
        /// <param name="tenureYears">The loan tenure in years.</param>
        /// <param name="tracingService">Tracing service for logging.</param>
        /// <returns>The calculated EMI amount, rounded to 2 decimal places.</returns>
        private static decimal CalculateEMI(decimal principalAmount, decimal annualInterestRate, int tenureYears, ITracingService tracingService)
        {
            try
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: CalculateEMI - Input: Principal={principalAmount}, AnnualRate={annualInterestRate}%, TenureYears={tenureYears}");

                // Convert annual interest rate to monthly rate (annual percentage to monthly decimal)
                // Formula: Monthly Rate = Annual Rate ÷ 12 ÷ 100
                decimal monthlyInterestRate = annualInterestRate / 12 / 100;
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Monthly Interest Rate calculation: {annualInterestRate} / 12 / 100 = {monthlyInterestRate}");

                // Calculate number of months
                int numberOfMonths = tenureYears * 12;
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Number of Months calculation: {tenureYears} * 12 = {numberOfMonths}");

                // If monthly interest rate is zero, EMI = Principal / Number of Months (simple division)
                if (monthlyInterestRate == 0)
                {
                    tracingService?.Trace("LoanDisbursementEMICalculationPlugin: Interest rate is 0%, using simplified formula: EMI = Principal / Months");
                    decimal emiSimple = Math.Round(principalAmount / numberOfMonths, EMIRoundingDecimalPlaces);
                    tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Simple EMI = {principalAmount} / {numberOfMonths} = {emiSimple}");
                    return emiSimple;
                }

                // Standard EMI Formula: EMI = P * [r(1+r)^n] / [(1+r)^n - 1]
                // Step 1: Calculate (1 + r)
                decimal onePlusRate = 1 + monthlyInterestRate;
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: (1 + r) = 1 + {monthlyInterestRate} = {onePlusRate}");

                // Step 2: Calculate (1+r)^n
                decimal powerValue = (decimal)Math.Pow((double)onePlusRate, numberOfMonths);
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: (1+r)^n = {onePlusRate}^{numberOfMonths} = {powerValue}");

                // Step 3: Calculate numerator = P * r * (1+r)^n
                decimal numerator = principalAmount * monthlyInterestRate * powerValue;
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Numerator = {principalAmount} * {monthlyInterestRate} * {powerValue} = {numerator}");

                // Step 4: Calculate denominator = (1+r)^n - 1
                decimal denominator = powerValue - 1;
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Denominator = {powerValue} - 1 = {denominator}");

                // Step 5: Calculate EMI = numerator / denominator
                decimal emi = numerator / denominator;
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: EMI (unrounded) = {numerator} / {denominator} = {emi}");

                // Step 6: Round to configured decimal places
                decimal roundedEMI = Math.Round(emi, EMIRoundingDecimalPlaces);
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: EMI (rounded to {EMIRoundingDecimalPlaces} places) = {roundedEMI}");

                return roundedEMI;
            }
            catch (Exception ex)
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: Error during EMI calculation: {ex.Message}\nStack: {ex.StackTrace}");
                throw;
            }
        }

        /// <summary>
        /// Extracts a Money field value from the entity, supporting both Money and decimal types.
        /// Returns 0 if field is not present (which triggers database retrieval on Update).
        /// </summary>
        /// <param name="targetEntity">The target entity.</param>
        /// <param name="fieldLogicalName">The field's logical name.</param>
        /// <param name="tracingService">Tracing service for logging.</param>
        /// <returns>The Money field value as a decimal, or 0 if the field is not present.</returns>
        private static decimal GetMoneyFieldValue(Entity targetEntity, string fieldLogicalName, ITracingService tracingService)
        {
            if (targetEntity == null || string.IsNullOrWhiteSpace(fieldLogicalName))
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetMoneyFieldValue - Invalid parameters (entity or fieldName null)");
                return 0m;
            }

            if (!targetEntity.Contains(fieldLogicalName))
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetMoneyFieldValue - Field '{fieldLogicalName}' not present in targetEntity (will trigger database retrieval on Update)");
                return 0m;
            }

            object rawValue = targetEntity[fieldLogicalName];
            tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetMoneyFieldValue - Field '{fieldLogicalName}' found with type: {rawValue?.GetType().Name}");

            if (rawValue is Money moneyValue)
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetMoneyFieldValue - Money type detected, value: {moneyValue.Value}");
                return moneyValue.Value;
            }

            if (rawValue is decimal decimalValue)
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetMoneyFieldValue - Decimal type detected, value: {decimalValue}");
                return decimalValue;
            }

            tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetMoneyFieldValue - Unexpected type '{rawValue?.GetType().Name}' for field '{fieldLogicalName}'. Returning 0.");
            return 0m;
        }

        /// <summary>
        /// Extracts a Decimal field value from the entity.
        /// Returns 0 if field is not present (which triggers database retrieval on Update).
        /// </summary>
        /// <param name="targetEntity">The target entity.</param>
        /// <param name="fieldLogicalName">The field's logical name.</param>
        /// <param name="tracingService">Tracing service for logging.</param>
        /// <returns>The Decimal field value, or 0 if the field is not present.</returns>
        private static decimal GetDecimalFieldValue(Entity targetEntity, string fieldLogicalName, ITracingService tracingService)
        {
            if (targetEntity == null || string.IsNullOrWhiteSpace(fieldLogicalName))
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetDecimalFieldValue - Invalid parameters (entity or fieldName null)");
                return 0m;
            }

            if (!targetEntity.Contains(fieldLogicalName))
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetDecimalFieldValue - Field '{fieldLogicalName}' not present in targetEntity (will trigger database retrieval on Update)");
                return 0m;
            }

            object rawValue = targetEntity[fieldLogicalName];
            tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetDecimalFieldValue - Field '{fieldLogicalName}' found with type: {rawValue?.GetType().Name}");

            if (rawValue is decimal decimalValue)
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetDecimalFieldValue - Decimal type detected, value: {decimalValue}");
                return decimalValue;
            }

            if (rawValue is int intValue)
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetDecimalFieldValue - Int type detected, converting to decimal: {intValue}");
                return intValue;
            }

            if (rawValue is long longValue)
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetDecimalFieldValue - Long type detected, converting to decimal: {longValue}");
                return longValue;
            }

            if (rawValue is double doubleValue)
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetDecimalFieldValue - Double type detected, converting to decimal: {doubleValue}");
                return (decimal)doubleValue;
            }

            tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetDecimalFieldValue - Unexpected type '{rawValue?.GetType().Name}' for field '{fieldLogicalName}'. Returning 0.");
            return 0m;
        }

        /// <summary>
        /// Extracts an integer field value from the entity.
        /// Returns 0 if field is not present (which triggers database retrieval on Update).
        /// </summary>
        /// <param name="targetEntity">The target entity.</param>
        /// <param name="fieldLogicalName">The field's logical name.</param>
        /// <param name="tracingService">Tracing service for logging.</param>
        /// <returns>The integer field value, or 0 if the field is not present.</returns>
        private static int GetIntFieldValue(Entity targetEntity, string fieldLogicalName, ITracingService tracingService)
        {
            if (targetEntity == null || string.IsNullOrWhiteSpace(fieldLogicalName))
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetIntFieldValue - Invalid parameters (entity or fieldName null)");
                return 0;
            }

            if (!targetEntity.Contains(fieldLogicalName))
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetIntFieldValue - Field '{fieldLogicalName}' not present in targetEntity (will trigger database retrieval on Update)");
                return 0;
            }

            object rawValue = targetEntity[fieldLogicalName];
            tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetIntFieldValue - Field '{fieldLogicalName}' found with type: {rawValue?.GetType().Name}");

            if (rawValue is int intValue)
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetIntFieldValue - Int type detected, value: {intValue}");
                return intValue;
            }

            if (rawValue is decimal decimalValue)
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetIntFieldValue - Decimal type detected, converting to int: {(int)decimalValue}");
                return (int)decimalValue;
            }

            if (rawValue is long longValue)
            {
                tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetIntFieldValue - Long type detected, converting to int: {(int)longValue}");
                return (int)longValue;
            }

            tracingService?.Trace($"LoanDisbursementEMICalculationPlugin: GetIntFieldValue - Unexpected type '{rawValue?.GetType().Name}' for field '{fieldLogicalName}'. Returning 0.");
            return 0;
        }
    }
}
