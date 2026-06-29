using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Client;
using System;

namespace Zen.LoanManagement.Plugins
{
    /// <summary>
    /// Loan Lead Income Validation Plugin
    /// 
    /// Purpose:
    ///   Validates that the customer's annual income meets the minimum eligibility criteria
    ///   of ₹3,00,000 before allowing Loan Lead creation or update.
    /// 
    /// Entity: zen_loanlead
    /// Messages: Create, Update
    /// Stage: Pre-Operation (20)
    /// Mode: Synchronous
    /// 
    /// Business Rule:
    ///   IF zen_annualincome < 300000 THEN throw error
    /// </summary>
    public class LoanLeadIncomeValidationPlugin : IPlugin
    {
        // Minimum eligible annual income in ₹
        private const decimal MinimumAnnualIncome = 300000M;

        // Error message to display to users
        private const string ErrorMessage = "Loan application cannot be created because the customer's annual income does not meet the minimum eligibility criteria.";

        // Entity logical name
        private const string EntityLogicalName = "zen_loanlead";

        // Field logical name
        private const string AnnualIncomeFieldName = "zen_annualincome";

        public void Execute(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            try
            {
                // Extract plugins execution context
                var context = (IPluginExecutionContext)serviceProvider.GetService(typeof(IPluginExecutionContext));

                if (context == null)
                {
                    throw new InvalidPluginExecutionException("Plugin execution context is null.");
                }

                // Validate execution context
                if (!ValidateExecutionContext(context))
                {
                    return;
                }

                // Get the target entity from Input Parameters
                var target = context.InputParameters.Contains("Target")
                    ? context.InputParameters["Target"] as Entity
                    : null;

                if (target == null)
                {
                    throw new InvalidPluginExecutionException("Target entity is missing from Input Parameters.");
                }

                // Validate entity logical name
                if (!target.LogicalName.Equals(EntityLogicalName, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                // Validate annual income
                ValidateAnnualIncome(target);
            }
            catch (InvalidPluginExecutionException)
            {
                // Re-throw InvalidPluginExecutionException to display to user
                throw;
            }
            catch (Exception ex)
            {
                // Wrap unexpected exceptions
                throw new InvalidPluginExecutionException($"An error occurred in the LoanLeadIncomeValidationPlugin: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Validates the execution context.
        /// </summary>
        /// <param name="context">The plugin execution context.</param>
        /// <returns>True if context is valid; otherwise false.</returns>
        private bool ValidateExecutionContext(IPluginExecutionContext context)
        {
            // Only execute on Create and Update messages
            if (context.MessageName != "Create" && context.MessageName != "Update")
            {
                return false;
            }

            // Only execute in Pre-Operation stage
            if (context.Stage != 20) // 20 = Pre-Operation
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// Validates that the annual income meets the minimum eligibility criteria.
        /// </summary>
        /// <param name="target">The target entity (Loan Lead).</param>
        /// <exception cref="InvalidPluginExecutionException">
        /// Thrown when annual income is less than the minimum eligible amount.
        /// </exception>
        private void ValidateAnnualIncome(Entity target)
        {
            // Check if annual income attribute exists on the entity
            if (!target.Contains(AnnualIncomeFieldName))
            {
                // Annual income field is not being updated, skip validation
                return;
            }

            // Get the annual income value
            var annualIncomeObject = target.GetAttributeValue<object>(AnnualIncomeFieldName);

            if (annualIncomeObject == null)
            {
                // If annual income is not provided, prevent creation
                throw new InvalidPluginExecutionException(ErrorMessage);
            }

            // Try to convert to decimal
            decimal annualIncome;
            if (!TryConvertToDecimal(annualIncomeObject, out annualIncome))
            {
                // If conversion fails, treat as invalid
                throw new InvalidPluginExecutionException(ErrorMessage);
            }

            // Validate against minimum threshold
            if (annualIncome < MinimumAnnualIncome)
            {
                throw new InvalidPluginExecutionException(ErrorMessage);
            }
        }

        /// <summary>
        /// Attempts to convert an object to a decimal value.
        /// Handles multiple numeric types, Money types, and string representations with thousands separators.
        /// </summary>
        /// <param name="value">The value to convert.</param>
        /// <param name="result">The converted decimal value.</param>
        /// <returns>True if conversion is successful; otherwise false.</returns>
        private bool TryConvertToDecimal(object value, out decimal result)
        {
            result = 0M;

            if (value == null)
            {
                return false;
            }

            try
            {
                // Handle Money type (D365 currency field)
                if (value is Money moneyValue)
                {
                    result = moneyValue.Value;
                    return true;
                }

                if (value is decimal decimalValue)
                {
                    result = decimalValue;
                    return true;
                }

                if (value is int intValue)
                {
                    result = (decimal)intValue;
                    return true;
                }

                if (value is long longValue)
                {
                    result = (decimal)longValue;
                    return true;
                }

                if (value is float floatValue)
                {
                    result = (decimal)floatValue;
                    return true;
                }

                if (value is double doubleValue)
                {
                    result = (decimal)doubleValue;
                    return true;
                }

                // Try parsing as string
                // Remove commas (thousands separators) to handle Indian number format (e.g., 3,00,000)
                string stringValue = value.ToString().Replace(",", "").Trim();

                if (decimal.TryParse(stringValue, out decimal parsedValue))
                {
                    result = parsedValue;
                    return true;
                }

                return false;
            }
            catch
            {
                return false;
            }
        }
    }
}
