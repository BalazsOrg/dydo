---
area: project
type: reference
---

# DYD-3402 - OpenCover join rebuild, red-check plants

The plant table of [the OpenCover join rebuild record](./dyd-1741-test-tooling-csharp-join.md), kept
apart for size. Every row comes from one fresh run of the driver (kept out of the repository) on
`6230f75c4`, the candidate. For each plant the driver:

1. checks each edit's old text occurs exactly once;
2. applies the edit;
3. runs the named rows with `python3.14 -m unittest discover -s DynaDocs.Tests/coverage/tests -p <file> -k <name>`
   under `systemd-run --user --scope -p MemoryMax=8G -p MemorySwapMax=0`;
4. keeps the raw log (`/tmp/dyd3402/results-r2/<plant>.log`);
5. restores the bytes and asserts their SHA-256.

Before the plants run, the driver lists every test method that no plant names; the list was empty.

C plants are in `coverage_methods`, the report reader, and J plants in `join_methods` and its owners. J10
is in `positions.contains`. C21 makes two edits (the two places the excluded tokens are filtered); every
other plant makes one.

Results: 38 of 39 are RED. J02 survives, as the record's Findings explain.

Some first failures are an error rather than an assertion:
- **C11 and C16** fail with a `KeyError`: a missing field is no longer refused, and is then read.
- **J01** fails on the next check, which finds the generated document missing from the source inventory.

Each row still goes red, because the input was not refused as the measurement error the spec names.

| Plant | Planted in | Rows | Result | First failure |
|---|---|---|---|---|
| C01-two-modules-taken | `csharp_join.py` | test_the_module_must_be_the_one_original_assembly | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C02-any-module-name | `csharp_join.py` | test_the_module_must_be_the_one_original_assembly | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C03-any-alias | `csharp_join.py` | test_the_module_must_be_the_one_original_assembly | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C04-any-hash | `csharp_join.py` | test_the_module_must_be_the_one_original_assembly | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C05-duplicate-uid-ok | `csharp_join.py` | test_each_report_file_must_be_a_pdb_document_once | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C07-outside-documents-ok | `csharp_join.py` | test_each_report_file_must_be_a_pdb_document_once | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C08-signed-token-ok | `csharp_join.py` | test_each_method_must_carry_a_known_unique_token_and_its_signature | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C09-duplicate-token-ok | `csharp_join.py` | test_each_method_must_carry_a_known_unique_token_and_its_signature | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C10-any-signature | `csharp_join.py` | test_each_method_must_carry_a_known_unique_token_and_its_signature | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C11-sequence-fields-unchecked | `csharp_join.py` | test_each_sequence_point_must_be_complete_nonnegative_owned_and_unique | RED FAILED (errors=1) | KeyError: 'ec' |
| C12-sequence-negatives-ok | `csharp_join.py` | test_each_sequence_point_must_be_complete_nonnegative_owned_and_unique | RED FAILED (failures=2) | AssertionError: ValueError not raised |
| C14-sequence-ownership-unchecked | `csharp_join.py` | test_each_sequence_point_must_be_complete_nonnegative_owned_and_unique | RED FAILED (failures=2) | AssertionError: ValueError not raised |
| C15-sequence-duplicates-ok | `csharp_join.py` | test_each_sequence_point_must_be_complete_nonnegative_owned_and_unique | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C16-branch-fields-unchecked | `csharp_join.py` | test_each_branch_point_must_be_complete_owned_and_its_uspid_new_in_the_module | RED FAILED (errors=1) | KeyError: 'offsetend' |
| C17a-branch-negatives-ok | `csharp_join.py` | test_each_branch_point_must_be_complete_owned_and_its_uspid_new_in_the_module | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C17b-branch-ownership-unchecked | `csharp_join.py` | test_each_branch_point_must_be_complete_owned_and_its_uspid_new_in_the_module | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C18-branch-uspid-per-method | `csharp_join.py` | test_each_branch_point_must_be_complete_owned_and_its_uspid_new_in_the_module | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C19-missing-token-ok | `csharp_join.py` | test_an_eligible_token_missing_from_the_report_fails, test_a_structural_member_is_not_required | RED FAILED (failures=2) | AssertionError: ValueError not raised |
| C20-every-method-eligible | `csharp_join.py` | test_a_method_with_no_maintained_point_is_not_required, test_each_maintained_method_is_read_by_its_token_with_its_lines_and_branches | RED FAILED (failures=1, errors=1) | ValueError: Missing physical token coverage: [100663299, 100 |
| C21-structural-still-required | `csharp_join.py` | test_a_structural_member_is_not_required | RED FAILED (errors=1) | ValueError: Missing physical token coverage: [100663298] |
| C22-structural-token-dropped | `csharp_join.py` | test_a_structural_member_is_not_required | RED FAILED (failures=1) | AssertionError: Items in the first set but not the second: |
| C23-branch-hits-lost | `csharp_join.py` | test_each_maintained_method_is_read_by_its_token_with_its_lines_and_branches | RED FAILED (failures=1) | AssertionError: Lists differ: [(7, 0), (8, 1)] != [(7, 0), ( |
| J01-other-origins-counted | `csharp_join.py` | test_only_maintained_points_count_and_other_origins_are_excluded_by_origin | RED FAILED (errors=1) | ValueError: Maintained PDB document absent from source inven |
| J02-mixed-origin-ok | `csharp_join.py` | test_a_method_mixing_a_maintained_point_with_another_origin_is_a_measurement_error | SURVIVED OK |  |
| J03-checksum-unchecked | `csharp_join.py` | test_a_maintained_document_must_still_match_its_pdb_checksum | RED FAILED (failures=2) | AssertionError: ValueError not raised |
| J04-sha1-unsupported | `csharp_join.py` | test_a_maintained_document_must_still_match_its_pdb_checksum | RED FAILED (errors=1) | ValueError: Unsupported PDB checksum algorithm: ('src/A.cs', |
| J05-body-owner-unnamed | `csharp_join.py` | test_each_point_and_branch_goes_to_the_member_whose_emitted_body_owns_it | RED FAILED (failures=1) | AssertionError: Items in the first set but not the second: |
| J06-body-branches-lost | `csharp_join.py` | test_each_point_and_branch_goes_to_the_member_whose_emitted_body_owns_it | RED FAILED (failures=1) | AssertionError: Tuples differ: ({'3': 2}, 2) != ({'3': 2}, 0 |
| J07-constructor-as-normal | `csharp_join.py` | test_a_field_initializer_goes_with_its_constructor | RED FAILED (errors=1) | ValueError: Missing or ambiguous source owner: src/B.cs:2:8 |
| J08-constructor-order-empty | `csharp_join.py` | test_a_field_initializer_goes_with_its_constructor | RED FAILED (failures=1) | AssertionError: Lists differ: [['B.x'], ['B..ctor']] != [] |
| J09-declared-anchor-ignored | `csharp_join.py` | test_a_lambda_owns_its_own_body_and_a_member_that_is_one_lambda_owns_its_emitted_body | RED FAILED (errors=1) | ValueError: Authored methods absent from emitted coverage jo |
| J10-span-end-inclusive | `positions.py` | test_a_point_on_a_members_end_column_is_outside_it | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| J11-semantic-mismatch-ok | `csharp_join.py` | test_an_owner_the_join_cannot_explain_stops_it | RED FAILED (failures=2) | AssertionError: ValueError not raised |
| J12-ambiguous-owner-first | `csharp_join.py` | test_an_owner_the_join_cannot_explain_stops_it | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| J13-duplicate-declared-ok | `csharp_join.py` | test_an_owner_the_join_cannot_explain_stops_it | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| J14-structural-counted | `csharp_join.py` | test_a_structural_member_is_audited_with_its_evidence_and_not_counted | RED FAILED (errors=1) | ValueError: Missing or ambiguous source owner: src/A.cs:4:13 |
| J15-uncovered-member-ok | `csharp_join.py` | test_a_join_that_cannot_account_for_every_point_stops | RED FAILED (errors=1) | KeyError: 'System.Void A::N()' |
| J16-absent-point-ok | `csharp_join.py` | test_a_join_that_cannot_account_for_every_point_stops | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| J17-unmapped-author-ok | `csharp_join.py` | test_a_join_that_cannot_account_for_every_point_stops | RED FAILED (failures=1) | AssertionError: ValueError not raised |
