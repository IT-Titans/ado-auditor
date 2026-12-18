# vNext

## What's Changed

- A token whose owner cannot be found no longer breaks the PDF report. The report lists it with the owner "Unknown", and the detail page of the token in the app shows "No Data" instead of an empty link to a user page that does not exist
- The PDF report is now downloaded under a name that is valid on every system and says what it holds: `Security Audit <organization> yyyy-MM-dd_HHmm.pdf`, with the creation time of the audit in UTC. Before, the app named the file after the time of the download with a colon in it, which browsers had to replace, and the name the report endpoint sent was the document title, with colons and, depending on the language of the server, slashes
- Times in the PDF report and in the dates the service returns to the app are now UTC, and the report prints them as `yyyy-MM-dd HH:mm UTC` whatever the language of the server is. Before, the report printed the local time of the server in the language of the server, and the app received a local server time marked as UTC when the server did not run in UTC
