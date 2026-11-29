# Offline frontend verification harness

The CLI embeds `harness.zip` as a manifest resource. A CLI build never runs npm. Verification needs a supported
Node.js release, but no npm, build step or downloads. The harness inspects the exports of a trusted built entry;
it does not render components or run the package's specs.

To regenerate the archive after reviewing dependency or harness changes, run `python3 rebuild.py` from this
folder with a supported Node.js release and npm 11 on `PATH`. The script installs the locked production dependency
closure without optional packages or lifecycle scripts and archives the complete runtime trees. Check reproducibility
by rerunning the script with the same npm, Python and zlib versions and comparing `shasum -a 256 harness.zip`.
Commit the re-generated archive alongside the sources. See [third-party notices](THIRD-PARTY.md).
