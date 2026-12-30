# API OpenShift deployment

This directory contains the API container `Dockerfile` and OpenShift templates for the devel, QA,
and production environments.

The Dockerfile builds and publishes the API with the .NET 10 SDK image, then runs the published
application in the .NET 10 ASP.NET Core runtime image. The container listens on port `8080`.

The templates define the build, image stream, service, route, and API deployment for each
environment. Only the [QA template](template-api-qa.yml) sets `Features__AiPocEnabled=true`,
which enables the AI test page at `/AiPoc`. Apply the flag to the running QA deployment when
rolling out this change; leave it unset in devel and production. Provide other application
settings and credentials through the deployment environment according to the
[API configuration documentation](../../../src/api/README.md).

The Docker build expects the repository root as its build context because it copies files from
both `aspnetcore/src/` and `aspnetcore/custom_nuget/`.
