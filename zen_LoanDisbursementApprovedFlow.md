# Power Automate Flow: Send Email When Loan Disbursement Is Approved

## Flow Name
Send Email When Loan Disbursement Approved

## Trigger
- Connector: Dataverse
- Action: When a row is modified
- Table: zen_loandisbursement

## Purpose
Send an email to the customer when the loan disbursement status changes to Approved.

## Recommended Flow Design
1. Trigger the flow when a disbursement record is modified.
2. Check whether the status changed to Approved.
3. Check whether the Customer Email field is populated.
4. Send a custom email to that customer.

## Trigger Condition
Use a condition so the flow only runs when the status changes to Approved from a previous non-Approved value.

### Exact condition expression
Use this expression in the trigger condition box:

```powerautomate
@and(
  equals(triggerOutputs()?['body/zen_disbursementstatus'], 'Approved'),
  not(equals(triggerOutputs()?['body/previous/zen_disbursementstatus'], 'Approved'))
)
```

### Email action configuration
- Action: Send an email (V2)
- To: @{triggerOutputs()?['body/zen_customeremail']}
- Subject: Loan Disbursement Approved
- Body:

Dear Customer,

Your loan disbursement has been approved successfully.

Thank you for choosing our bank.

Regards,

Loan Operations Team

### Optional blank-email check
Add a condition before sending the email:

```powerautomate
@not(empty(triggerOutputs()?['body/zen_customeremail']))
```

## Actions to Add
1. Trigger: When a row is modified
2. Condition: Check if current status is Approved and previous status was not Approved
3. Condition: Check if the Customer Email field is not blank
4. Action: Send an email (V2)

## Email Configuration
- To: Use the Customer Email field from the current loan disbursement record
- Subject: Loan Disbursement Approved
- Body:

Dear Customer,

Your loan disbursement has been approved successfully.

Thank you for choosing our bank.

Regards,

Loan Operations Team

## Step-by-Step Setup in Power Automate
1. Create a new cloud flow and choose the Dataverse trigger "When a row is modified".
2. Select the table "zen_loandisbursement".
3. In the trigger condition, paste the expression shown above.
4. Add a condition to verify the customer email field is not empty.
5. Add the "Send an email (V2)" action.
6. Set the recipient to the Customer Email field from the current record.
7. Set the subject to "Loan Disbursement Approved".
8. Set the body to the custom message shown above.
9. Save and turn on the flow.

## Notes
- This flow should not send an email on every update.
- It should only send when the status changes to Approved.
- If the Customer Email is empty, the flow should stop or skip the email step.

## Suggested Testing
- Change status from Pending to Approved -> email should be sent
- Save the record without changing status -> no email
- Change status from Approved to another value -> no email
- Change status from another value to a different non-Approved value -> no email
