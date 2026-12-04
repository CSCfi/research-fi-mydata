# Research.fi Mydata

Research.fi Mydata is a service for researchers to manage their public researcher profile. This
repository contains the ASP.NET Core API, its Public API contract package and tests, and the
Keycloak customizations and deployment configuration used by the service.

## Repository components

- [`aspnetcore/`](./aspnetcore/README.md) contains the .NET solution and API.
- [`keycloak/`](./keycloak/README.md) contains the custom Keycloak mapper and local development
  setup.
- [`plans/`](./plans/) contains implementation plans and summaries.

## Quick start

The API targets .NET 10. To build and test the solution from the repository root:

```sh
dotnet build aspnetcore/mydata.sln
dotnet test aspnetcore/mydata.sln
```

Running the API also requires deployment-specific configuration and access to its external
services. See the [API README](./aspnetcore/src/api/README.md) for runtime requirements and
configuration settings; it does not provide database provisioning instructions or credentials.

For the local Keycloak development stack, see [`keycloak/development/`](./keycloak/development/README.md).

## License

See [LICENSE](./LICENSE).
