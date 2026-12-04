# Keycloak OpenShift deployment

This directory contains the Keycloak container `Dockerfile` and OpenShift templates for the devel,
QA, and production environments.

The Dockerfile builds an optimized Keycloak image with the custom Research.fi mapper provider.
Templates define the image build, image stream, service, route, and deployment. The templates do
not include the complete environment-specific Keycloak database and secret configuration; that
configuration is deployment-specific.

See the [local development setup](../../development/README.md) for the Docker Compose environment,
and the [mapper README](../../custom/researchfi.mapper/README.md) for information about the custom
provider.