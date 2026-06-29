/**
 * Loan Disbursement Logic - Web Resource
 * Handles business logic for zen_loandisbursement table.
 *
 * Purpose: Makes zen_disbursementstatus mandatory when zen_managerapproval is set to Yes.
 */

/**
 * Resolves the form context from the execution context.
 * Falls back to Xrm.Page for compatibility.
 *
 * @param {Object} executionContext - The execution context from the form.
 * @returns {Object|null} The form context or null when unavailable.
 */
function getFormContext(executionContext) {
    if (executionContext) {
        if (typeof executionContext.getFormContext === "function") {
            return executionContext.getFormContext();
        }
        return executionContext;
    }

    if (typeof Xrm !== "undefined" && Xrm.Page) {
        return Xrm.Page;
    }

    return null;
}

/**
 * Applies the required-level rule to Disbursement Status based on Manager Approval.
 *
 * @param {Object} executionContext - The execution context from the form.
 */
function applyDisbursementStatusRequirement(executionContext) {
    try {
        var formContext = getFormContext(executionContext);

        if (!formContext || typeof formContext.getAttribute !== "function") {
            console.warn("Form context is unavailable.");
            return;
        }

        var managerApprovalAttribute = formContext.getAttribute("zen_managerapproval");
        var disbursementStatusAttribute = formContext.getAttribute("zen_disbursementstatus");

        if (!managerApprovalAttribute || !disbursementStatusAttribute) {
            console.warn("Required fields were not found on this form.");
            return;
        }

        var managerApprovalValue = managerApprovalAttribute.getValue();
        var isManagerApproved = managerApprovalValue === true || managerApprovalValue === 1;

        if (isManagerApproved) {
            disbursementStatusAttribute.setRequiredLevel("required");

            if (formContext.ui && typeof formContext.ui.setFormNotification === "function") {
                formContext.ui.setFormNotification(
                    "Disbursement Status is required when Manager Approval is Yes.",
                    "INFO",
                    "disbursementStatusNotification"
                );
            }
        } else {
            disbursementStatusAttribute.setRequiredLevel("none");

            if (formContext.ui && typeof formContext.ui.clearFormNotification === "function") {
                formContext.ui.clearFormNotification("disbursementStatusNotification");
            }
        }
    } catch (error) {
        console.error("Error in applyDisbursementStatusRequirement: " + error.message);

        var formContext = getFormContext(executionContext);
        if (formContext && formContext.ui && typeof formContext.ui.setFormNotification === "function") {
            formContext.ui.setFormNotification(
                "An error occurred while updating the Disbursement Status requirement.",
                "ERROR",
                "managerApprovalError"
            );
        }
    }
}

/**
 * Handles the OnChange event for zen_managerapproval.
 *
 * @param {Object} executionContext - The execution context from the form.
 */
function onManagerApprovalChange(executionContext) {
    applyDisbursementStatusRequirement(executionContext);
}
