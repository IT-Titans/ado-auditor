# vNext

## What's Changed

- Removed the option to keep the collected audit data in Redis, together with the package `StackExchange.Redis` and the Redis container of the local Compose setup. Nobody used it. The data of an audit is held in the memory of the backend and nowhere else. The settings `CACHES__CACHETYPE` and `REDISCACHE__CONFIGURATION` are ignored from now on
