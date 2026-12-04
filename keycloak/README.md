# Keycloak components

This directory contains the Research.fi Mydata Keycloak customization and deployment resources:

- [`custom/researchfi.mapper/`](./custom/researchfi.mapper/README.md) is a Java provider that
  customizes SAML identity-provider username mapping.
- [`development/`](./development/README.md) contains a Docker Compose stack for local Keycloak
  development and testing.
- [`openshift/rahti2/`](./openshift/rahti2/README.md) contains OpenShift templates and the
  Keycloak container build definition.

The mapper is compiled against the Keycloak version specified in its `pom.xml`; its jar is added
to the Keycloak images by the Dockerfiles.
