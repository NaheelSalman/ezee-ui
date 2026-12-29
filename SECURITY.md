# Security

Ezee UI is currently in development and does not have a production-supported release. Please use GitHub's private vulnerability reporting for sensitive issues if available, rather than publishing credentials, personal data or working exploit details in a public issue. Otherwise, open a minimal non-sensitive issue requesting a secure contact method.

Never pass untrusted filters or sort keys directly into a database command. Application providers must enforce tenant scope and data permissions, allowlist sort fields, validate bounds and parameterize search. The UI library does not grant access to backend data.

Package publishing will use scoped, short-lived credentials and tested versioned builds.
