# Security policy

## Supported versions

Security fixes go into the latest release. Please update to the [newest version](https://github.com/Marshmallow-Projects/Windows-Centered/releases/latest) before reporting.

## Reporting a vulnerability

**Please don't open a public issue for security problems.**

Report them privately through GitHub instead: open the repository's **Security** tab and choose **Report a vulnerability**, or go straight to [this form](https://github.com/Marshmallow-Projects/Windows-Centered/security/advisories/new). Only the maintainers can see the report.

Please include:

- what the problem is and what an attacker could do with it,
- steps to reproduce, and the app and Windows versions you used.

We'll acknowledge your report within a few days and keep you updated while we work on a fix. Once a fix is released, we're happy to credit you in the advisory if you'd like.

## Scope

Windows-Centered runs as administrator where possible, so issues like these are especially relevant:

- something that lets another program or user run code through Windows-Centered,
- something that makes it act on things it shouldn't,
- anything involving the "Run at startup" task.

The feedback relay in `relay/` is also in scope.
