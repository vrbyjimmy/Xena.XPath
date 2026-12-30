# QT3 (`qt3tests`, XPath 3.1 / F&O 3.1): failing cases of Xena.XPath

The W3C suite runs as the test `QT3Test.TheQT3SuitePasses` (port of phoxtrot's `QT3IT`), on the suite of commit
`201a6e466940cdfc727f4babfedcde5332b9f578` (2026-05-14), downloaded on the first run (`QT3Suite`). Measured 2026-12-27:
22,087 cases pass, none fails, 9,734 are skipped.

Every failing case must be named here in backticks under a heading with its status and reason, or the test fails. Remove
an entry when its case passes. Compare the fail list (`qt3/qt3-fails.txt` of the test output) by name, never by count.

## Skipped (not failures)

- `spec-inapplicable`: XQuery-only cases and XPath 2.0/3.0-only behaviour, as in phoxtrot.
- `feature-not-claimed:fn-load-xquery-module` and `feature-not-claimed:remote_http`, as in phoxtrot: no XQuery
  processor, and the suite runs offline.
- `feature-not-claimed:schemaImport` and `feature-not-claimed:schemaValidation`: the port has no XSD processor,
  so no schema is imported and no source is validated. A case whose environment has a
  source with `validation="strict"` or `"lax"` needs a schema-aware processor too and is skipped the same way
  (`K2-DataFunc-6`, `fn-element-with-id-*`). phoxtrot runs them with its native validator (`phoxtrot-xsd`).
- `feature-not-claimed:fn-transform-XSLT` and `fn-transform-XSLT30`: the port has no XSLT processor; `fn:transform`
  is in the function library and raises FOXT0004, so the cases that need the absence of the features run and pass.

## Failing cases

None.
