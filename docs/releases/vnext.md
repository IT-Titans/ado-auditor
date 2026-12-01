# vNext

## What's Changed

- Removed the ASP.NET Core 2 package `Microsoft.AspNetCore.Http.Abstractions` from the client project. The query strings of the requests to Azure DevOps are built with the same encoder as before and are unchanged
- The README says what ADO Auditor does, what it audits and how to start it locally. Two errors in the development guides are corrected

## What's fixed

- Fixed the global error page always saying "Page not found". It now shows the message that belongs to the status, and the message for a rejected token no longer asks the user to sign in
- Removed placeholder texts from the audit overview that described checks the product does not perform. They were not visible, but they were part of the page
