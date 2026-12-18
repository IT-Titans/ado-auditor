# Local docker environment

The local docker environment aims to assist in the development and helps to test changes made locally.

## Setup

You need to provide environment variables for the local docker services to run.

Copy the `.env.sample` file and edit it as needed.

```sh
cp .env.sample .env
```

Six values are empty in `.env.sample` and have to be filled in, because `docker-compose.yaml` marks them as required and Compose stops with an error otherwise:

- `AZURECOMMUNICATIONSERVICE__CONNECTIONSTRING`
- `FEEDBACK__RECEIVER`, `CONTACT__RECEIVER`, `USERCONSENT__RECEIVER`, `AUDITLOGS__RECEIVER` and `ERRORREPORTS__RECEIVER`

The backend sends a consent mail before every audit and does not start the audit when that mail cannot be sent. An audit therefore only runs with the connection string of an Azure Communication Services resource that works.

Compose hands a container only the variables that `docker-compose.yaml` lists for it. Every setting described in `.env.sample` is listed there. A setting you add to `.env` yourself reaches a container only after you add it to the `environment` list of that service as well.

## Run

To build and run the local docker images, run the services locally using the `docker-compose.yaml` file:

```sh
docker compose up -d --build
```

The frontend is then available at http://localhost:8081 and the API at http://localhost:8080.

To inspect the logs, run:

```sh
docker compose logs -f
```
