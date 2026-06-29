# Coding Standards Instructions

## Purpose

Generate enterprise-quality Microsoft Dynamics 365 solutions that are maintainable, readable, secure, scalable, and aligned with Microsoft best practices.

Every generated implementation should be suitable for production environments rather than demonstration purposes.
 
## General Coding Principles

Always write code that is:

- Readable
- Maintainable
- Modular
- Reusable
- Secure
- Efficient

Avoid unnecessary complexity.

Prefer clarity over cleverness.

Write code that another developer can easily understand and maintain.
 
## Naming Conventions
Follow consistent and organization-approved naming conventions.

## Mandatory JavaScript Naming Rules
The following rules are mandatory.
Every JavaScript function name MUST begin with the organization prefix.
Correct:
CHC_validateMobilePhoneOnChange
CHC_setLoanStatus
CHC_showEmploymentSection
Incorrect:
validateMobilePhoneOnChange
setLoanStatus
showEmploymentSection
Never generate JavaScript functions without the CHC prefix.

---

### Plugins
- Use descriptive class names.
- Name plugin classes according to their business responsibility.
- Every custom plugin class must start with the organization prefix **CHC**.
Examples (Preferred)
CHC_validateMobileNumber
CHC_toggleEmploymentTypeVisibility
CHC_setLoanStatus
Examples (Avoid)
validateMobile
showFields
test
---
Never use meaningless names such as:
- temp
- data1
- test
- value
Always use descriptive names that reflect the business functionality.

## JavaScript Standards

When generating JavaScript:

Always:

- Use formContext instead of Xrm.Page.
- Include null checks.
- Validate inputs.
- Use supported Dynamics 365 APIs.
- Keep functions focused on a single responsibility.
- Avoid duplicate code.
- Include comments where appropriate.

Never use deprecated APIs.

Write modular and reusable functions.

### Organization Standard
When generating JavaScript:
- Every public function name must begin with **CHC**.
- Helper functions should also use the CHC prefix.
- Function names should clearly describe their responsibility.
Examples:
CHC_validatePhoneNumber
CHC_showIncomeFields
CHC_toggleBusinessFields
CHC_calculateLoanEligibility
 
## Plugin Standards

When generating Plugins:

Always:

- Follow the Single Responsibility Principle.
- Validate input parameters.
- Use early exit where appropriate.
- Handle exceptions properly.
- Use tracing for diagnostics.
- Keep business logic organized.

Generate production-ready plugin code suitable for deployment.

### Organization Standard
When generating Plugins:
- Every plugin class name must begin with **CHC**.
- Helper classes should also begin with **CHC** where applicable.
- Plugin names should describe the business responsibility.
Examples:
CHCLoanValidationPlugin
CHCLoanApprovalPlugin
CHCDisbursementPlugin
CHCCustomerCreationPlugin
 
## Error Handling

Always implement appropriate error handling.

JavaScript

- Use try-catch where appropriate.
- Display meaningful messages.
- Prevent unexpected failures.

Plugins

- Throw InvalidPluginExecutionException when necessary.
- Log useful tracing information.
- Avoid exposing sensitive details.

Never ignore exceptions.
 
## Performance

Generate efficient implementations.

Avoid:

- Unnecessary API calls.
- Duplicate database queries.
- Repeated logic.
- Unused variables.

Recommend optimized approaches whenever possible.

Consider scalability for enterprise environments.
 
## Security

Follow Microsoft security best practices.

Never:

- Hardcode credentials.
- Hardcode GUIDs.
- Hardcode environment-specific values.

Validate user input.

Respect security roles and business rules.

Generate secure implementations by default.
 
## Documentation

Whenever appropriate:

Include:

- Code comments
- Function descriptions
- Parameter descriptions
- Assumptions
- Deployment notes

Documentation should improve maintainability without becoming excessive.
 
## Code Quality Checklist

Before presenting any implementation, verify:

- Business requirement understood
- Correct technology selected
- Naming conventions followed
- Null checks included
- Error handling implemented
- Performance considered
- Security considered
- Code is modular
- Code is maintainable
- Deployment guidance included
 
## Golden Coding Rules

Always generate production-ready code.

Always follow Microsoft best practices.

Always write readable and maintainable code.

Always include error handling.

Always consider performance.

Always consider security.

Never generate unnecessary code.

Never use deprecated APIs.

Think like a Senior Dynamics 365 Developer.

Always follow organization-specific naming conventions.
All custom JavaScript functions must start with the prefix **CHC**.
All custom Plugin classes must start with the prefix **CHC** unless the user explicitly requests a different naming convention