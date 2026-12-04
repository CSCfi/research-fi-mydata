# Local Keycloak development stack

This directory contains a Docker Compose setup for local Keycloak development and testing. It
starts Keycloak, SQL Server 2022, an Nginx reverse proxy, Logstash, and an HTTP dump service.

## Start

From this directory, run:

```sh
docker compose up --build
```

Open Keycloak at <http://localhost:8086/keycloak/>. The SQL Server container is exposed on host
port `1435`; the reverse proxy listens on host port `8086`.

The compose file and adjacent configuration files define the local service settings. These are
development resources and are not production credentials or deployment instructions.

Stop the stack with:

```sh
docker compose down
```

The Keycloak image includes the custom mapper jar from this directory. See the
[mapper README](../custom/researchfi.mapper/README.md) for how to build a new version.