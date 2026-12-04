# Research.fi Keycloak username mapper

This Java provider customizes Keycloak's SAML username template mapping. It hashes the username
derived from the external identity before it is stored in Keycloak. The project use case is the
national identification number used as a persistent identifier in Suomi.fi authentication.

The mapper extends Keycloak's `UsernameTemplateMapper`. Its provider ID is
`researchfi-saml-username-idp-mapper`; existing identity-provider mapper configurations depend on
that ID.

## Build

The mapper is built in Docker. The `pom.xml` currently targets Java 21 and Keycloak 26.8.0.
From this directory, run:

```sh
./build.sh
```

The script builds the Maven project in a Docker image and copies the resulting artifact to
`researchfi-mapper.jar` in this directory. Maven downloads the Keycloak dependencies declared by
`pom.xml`; Keycloak supplies its libraries when the provider runs.

## Updating the mapper

When changing the Keycloak version, update `keycloakVersion` in `pom.xml` and the Keycloak image
tags in both `keycloak/development/Dockerfile-dev` and
`keycloak/openshift/rahti2/Dockerfile`, then rebuild and test the mapper against that version.
Increase the artifact `<version>` in `pom.xml` for a new mapper release.

The Keycloak Dockerfiles use a versioned jar named
`researchfi.mapper-<mapper-version>.jar`. After building:

1. Copy the resulting jar to `keycloak/custom/build_dependencies/` with the versioned filename.
2. Update the jar filename references in both Keycloak Dockerfiles.
3. Keep the matching versioned jar in `keycloak/development/`; the development Dockerfile copies
   the jar from that directory.
4. Build and start the local stack as documented in
   [`keycloak/development/README.md`](../../development/README.md).

The OpenShift Dockerfile retrieves the versioned jar from the repository's `master` branch, so
that jar must be available there before building the image from that branch.

## Verify

Confirm that the image builds and Keycloak starts successfully. In the admin console, the
`identity-provider-mapper` provider list should include
`researchfi-saml-username-idp-mapper`. Test login with the same identifier before and after the
Keycloak upgrade and confirm that the resulting username remains identical; the mapper generates a
32-character hexadecimal MD5 hash of the upper-case identifier.