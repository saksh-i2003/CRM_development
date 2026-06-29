Requirement Summary
- Entity: `zen_loanapplication`
- When `zen_employmenttype` equals option value `123450002` (Business) → show `zen_monthlyincome` and `zen_creditscore`.
- When not Business → hide both immediately when the value changes, and clear their values.
- Rule must run on form load and whenever `zen_employmenttype` changes; scope: All Forms.

Recommended Technology
- Business Rule (client-side)

Why
- Runs client-side and executes immediately on field changes and form load.
- No custom code to maintain; configurable by admins in the solution editor.
- Applies consistently across forms when scope is set to All Forms.

Information Collected
- Entity Logical Name: `zen_loanapplication`
- Employment Type attribute: `zen_employmenttype` (OptionSet) — Business = `123450002`
- Monthly Income attribute: `zen_monthlyincome`
- Credit Score attribute: `zen_creditscore`
- Scope: All Forms
- Clear values when hiding: Yes

Business Rule Implementation (Power Apps maker steps)
1. Open Power Apps -> Solutions and open the solution containing `zen_loanapplication` (or create a new solution).
2. Add -> Business Rule.
3. Name: `BR_ShowIncomeCredit_When_EmploymentType_Business`.
4. Table: `zen_loanapplication`.
5. Scope: All Forms.
6. Designer:
   - Add a Condition step:
     - Label: `EmploymentTypeIsBusiness`
     - Condition: `zen_employmenttype` Equals `123450002` (use the numeric OptionSet value)
   - Under the Condition (If True): add two Action steps:
     - Show Field: `zen_monthlyincome`
     - Show Field: `zen_creditscore`
   - Add an Else branch (If False): add three Action steps:
     - Hide Field: `zen_monthlyincome`
     - Hide Field: `zen_creditscore`
     - Set Field Value: `zen_monthlyincome` -> leave blank (clears value)
     - Set Field Value: `zen_creditscore` -> leave blank (clears value)
   - Notes: Business Rule designer groups actions; ensure the Clear actions are placed after the Hide actions in the Else branch.
7. Save the Business Rule.
8. Turn on the toggle `Run this rule when a form is loaded` (Business Rules run on load by default; confirm in the designer settings).
9. Activate the Business Rule.

How this works (technical)
- The Condition checks the OptionSet numeric value `123450002` (Business).
- When true: the rule shows the two fields on the form.
- When false: the rule hides both fields and clears their values.
- Because scope is All Forms, the rule applies to every main form for the entity. Business Rules execute client-side and also server-side when appropriate.

Activation / Deployment
- After activation the rule is effective immediately for users in the environment.
- To move between environments, include the Business Rule in a solution, export the solution, and import in target environment.
- If deploying to multiple environments (dev → test → prod), follow your normal solution import/export process and activate the rule after import.

Testing Scenarios (minimum 5)
1. New record, Employment Type = Business
   - Steps: Open new form, set `zen_employmenttype` to Business.
   - Expected: `zen_monthlyincome` and `zen_creditscore` visible and editable.
2. Change from Business → Other
   - Steps: Set `zen_employmenttype` to Business, enter values for the two fields, then change `zen_employmenttype` to a non-Business option.
   - Expected: Fields become hidden and their values are cleared.
3. Form Load with existing record where Employment Type = Business
   - Steps: Open existing record with `zen_employmenttype` = Business.
   - Expected: Fields visible.
4. Form Load with existing record where Employment Type ≠ Business
   - Steps: Open existing record with `zen_employmenttype` not Business and non-empty values in income/credit.
   - Expected: Fields hidden and values cleared (because rule runs on load and clears them).
5. Rapid toggle
   - Steps: Change `zen_employmenttype` repeatedly between Business and other values.
   - Expected: Visibility toggles immediately; on hiding the fields their values are cleared.

Expected Behaviour
- Visibility toggles immediately on change.
- Hidden fields are cleared to prevent stale data being saved for non-Business records.
- Applies to all main forms where the table is used.

Best Practices
- Use the numeric OptionSet value (`123450002`) — label comparisons are less reliable across languages.
- Apply scope `All Forms` only if all forms should behave identically. Otherwise create form-specific rules.
- Keep Business Rules simple; for complex logic prefer client script or plugin.
- Document the rule name and purpose in the solution description for future maintainers.
- Test in a sandbox environment and include test records demonstrating both branches.

Future Enhancements
- Make `Monthly Income` required when visible (set Business Rule action `Set Business Required` when true).
- Add audit (change history) when Income or Credit Score are cleared.
- Move the OptionSet values to a configuration/metadata table if more values become dynamic.

File created: `zen_ShowIncomeCredit_BusinessRule.md`

Follow-up
Would you like me to generate the Business Rule as an exported solution (XML) you can import, or is the step-by-step UI guidance sufficient?