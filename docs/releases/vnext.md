# vNext

## What's Changed

- Removed the option to keep the collected audit data in Redis, together with the package `StackExchange.Redis` and the Redis container of the local Compose setup. Nobody used it. The data of an audit is held in the memory of the backend and nowhere else. The settings `CACHES__CACHETYPE` and `REDISCACHE__CONFIGURATION` are ignored from now on

## What's fixed

- Corrected the answer to "Can I trust your solution?" in the FAQ. It said that only the compiled result of an audit is kept. The data read from the organization is kept for the same time, and the answer now says so. It also states that the personal access token is discarded as soon as the audit has read its data
