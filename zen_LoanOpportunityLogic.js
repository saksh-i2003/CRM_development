/**
 * Opportunity Approval Status Logic - Web Resource
 *
 * Table: zen_loanopportunity
 * Rule:
 *   Approved stage   -> Approval Status = Approved
 *   Rejected stage   -> Approval Status = Rejected
 *   All other stages -> Approval Status = Under Review
 */

const STAGE_FIELD = "zen_opportunitystage";
const APPROVAL_STATUS_FIELD = "zen_approvalstatus";

const OpportunityStage = {
    APPROVED: 123450004,
    REJECTED: 123450005
};

const ApprovalStatus = {
    UNDER_REVIEW: 123450001,
    APPROVED: 123450002,
    REJECTED: 123450003
};

/**
 * Resolves the form context from the execution context.
 * Supports both modern executionContext and legacy Xrm.Page.
 *
 * @param {Object} executionContext - The form execution context.
 * @returns {Object|null} The form context or null if unavailable.
 */
function getFormContext(executionContext) {
    if (executionContext && typeof executionContext.getFormContext === "function") {
        return executionContext.getFormContext();
    }

    if (executionContext) {
        return executionContext;
    }

    if (typeof Xrm !== "undefined" && Xrm.Page) {
        return Xrm.Page;
    }

    return null;
}

/**
 * Maps Opportunity Stage values to the corresponding Approval Status.
 *
 * @param {number} stageValue - The value of the stage option set.
 * @returns {number} The matching approval status option set value.
 */
function mapStageToApprovalStatus(stageValue) {
    switch (stageValue) {
        case OpportunityStage.APPROVED:
            return ApprovalStatus.APPROVED;
        case OpportunityStage.REJECTED:
            return ApprovalStatus.REJECTED;
        default:
            return ApprovalStatus.UNDER_REVIEW;
    }
}

/**
 * Updates the Approval Status field based on the Opportunity Stage option set value.
 *
 * @param {Object} executionContext - The form execution context.
 */
function updateOpportunityApprovalStatus(executionContext) {
    var formContext = getFormContext(executionContext);
    if (!formContext || typeof formContext.getAttribute !== "function") {
        console.warn("Form context is unavailable.");
        return;
    }

    var stageAttribute = formContext.getAttribute(STAGE_FIELD);
    var approvalStatusAttribute = formContext.getAttribute(APPROVAL_STATUS_FIELD);

    if (!stageAttribute || !approvalStatusAttribute) {
        console.warn("Opportunity Stage or Approval Status field not found on this form.");
        return;
    }

    try {
        var stageValue = stageAttribute.getValue();
        var approvalStatusValue = mapStageToApprovalStatus(stageValue);
        approvalStatusAttribute.setValue(approvalStatusValue);
    } catch (error) {
        console.error("Error in updateOpportunityApprovalStatus: " + error.message);

        if (formContext.ui && typeof formContext.ui.setFormNotification === "function") {
            formContext.ui.setFormNotification(
                "An error occurred while updating Approval Status.",
                "ERROR",
                "approvalStatusUpdateError"
            );
        }
    }
}

/**
 * Handler for the zen_opportunitystage OnChange event.
 *
 * @param {Object} executionContext - The form execution context.
 */
function onOpportunityStageChange(executionContext) {
    updateOpportunityApprovalStatus(executionContext);
}

/**
 * Optional OnLoad handler to ensure Approval Status is aligned with stage when the form opens.
 * Register this function on form OnLoad if you want immediate synchronization.
 *
 * @param {Object} executionContext - The form execution context.
 */
function onOpportunityFormLoad(executionContext) {
    updateOpportunityApprovalStatus(executionContext);
}
