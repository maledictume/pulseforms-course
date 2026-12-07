# UI contract

Product: a Russian-language survey and quiz application, inspired by the workflow of Google Forms.
Primary job: create a form, publish a link, receive anonymous aggregate responses, close collection, inspect results.
The default authenticated view is the actual dashboard, without a marketing landing page.

Visual direction: quiet workspace, forest-green actions, cream sidebar, white writing surfaces, sage/clay/slate accents, restrained typography. A small paper-form preview and typographic asterisk distinguish survey cards. Google Forms is a workflow reference supplied by the user, not a pixel-copy target.

Viewports: 1440x900, 390x844. Desktop: fixed sidebar and three-column survey grid. Mobile: accessible drawer navigation, two-column cards, single-column editor, wrapped toolbars, full-width submit button. Labels, visible focus, semantic fieldsets/legends, modal focus management, skip link, reduced-motion support.

States:
- Loading: spinner with status text; no invented counts.
- Empty: explanation, create-form action or catalog-empty message.
- Error: error text with retry; unsuccessful mutations preserve entered content.
- Partial: durable forms/results remain available if notifications fail; inbox explicitly says unavailable and retries.
- Success: toast on save/publish, separate receipt after submission, quiz score when applicable.
- Permission: sign-in prompt for account-only forms; owner/admin authorization errors with safe navigation.

Important constraints: no respondent names or account IDs in result UI; correct answers absent from public API; no fake demo records; archived forms stop collecting but owners retain results; upload names may disclose identity, stated beside file input.
