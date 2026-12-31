---
area: project
type: reference
---

# DYD-3402 - OpenCover join rebuild, red-check plants

The plant table of [the OpenCover join rebuild record](./dyd-1741-test-tooling-csharp-join.md), kept
apart for size. Every row comes from one fresh run of the driver (kept out of the repository) on
`a0e915d0d`, the round-2 fix. For each plant the driver:

1. checks each edit's old text occurs exactly once;
2. applies the edit;
3. runs the named rows with `python3.14 -m unittest discover -s DynaDocs.Tests/coverage/tests -p <file> -k <name>`
   under `systemd-run --user --scope -p MemoryMax=8G -p MemorySwapMax=0`;
4. keeps the raw log (`/tmp/dyd3402/results-r4/<plant>.log`);
5. restores the bytes and asserts their SHA-256.

Before the plants run, the driver lists every test method that no plant names; the list was empty. After
the run, the area passed again: 24 of 24.

C plants are in `coverage_methods`, the report reader, and J plants in `join_methods` and its owners. J10
is in `positions.contains`. C21 makes two edits; every other plant makes one. C24 and C24j are the same edit,
red-checked against the reader's row and the join's.

Round 1 added C24-C28 and J18-J23, one per counterexample DYD-3416 proposed. Round 2 adds J24 and J25 for
DYD-3420's two counterexamples, and makes J19 the faithful move it described:
- **J24** reads the declaration check as overlap instead of containment, and the property's refusal twin
  is accepted.
- **J19** reads each method's coverage before the structural check, and the excluded getter has none.
- **J25** requires coverage of the copy constructor alone.

Each fails for that reason, and the area passed again after the run. Results: 52 of 53 are RED.

**J02 survives, by design.** It deletes the mixed-origin check, and the source-inventory check still refuses
every real mixed method (see the record's Findings). J23 is the mixed-origin row's red check instead: it
silently drops a mixed method's non-maintained points before origin accounting, keeping wholly generated
and package methods, and the row goes red for lack of the rejection.

Some first failures are an error rather than an assertion. C11 and C16 fail with a `KeyError`: a missing
field is no longer refused, and is then read. Their rows now omit each required field in its own subcase;
the log shows the first.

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
| C11-sequence-fields-unchecked | `csharp_join.py` | test_each_sequence_point_must_be_complete_nonnegative_owned_and_unique | RED FAILED (errors=9) | KeyError: 'vc' |
| C12-sequence-negatives-ok | `csharp_join.py` | test_each_sequence_point_must_be_complete_nonnegative_owned_and_unique | RED FAILED (failures=2) | AssertionError: ValueError not raised |
| C14-sequence-ownership-unchecked | `csharp_join.py` | test_each_sequence_point_must_be_complete_nonnegative_owned_and_unique | RED FAILED (failures=2) | AssertionError: ValueError not raised |
| C15-sequence-duplicates-ok | `csharp_join.py` | test_each_sequence_point_must_be_complete_nonnegative_owned_and_unique | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C16-branch-fields-unchecked | `csharp_join.py` | test_each_branch_point_must_be_complete_owned_and_its_uspid_new_in_the_module | RED FAILED (errors=8) | KeyError: 'vc' |
| C17a-branch-negatives-ok | `csharp_join.py` | test_each_branch_point_must_be_complete_owned_and_its_uspid_new_in_the_module | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C17b-branch-ownership-unchecked | `csharp_join.py` | test_each_branch_point_must_be_complete_owned_and_its_uspid_new_in_the_module | RED FAILED (failures=2) | AssertionError: ValueError not raised |
| C18-branch-uspid-per-method | `csharp_join.py` | test_each_branch_point_must_be_complete_owned_and_its_uspid_new_in_the_module | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C19-missing-token-ok | `csharp_join.py` | test_an_eligible_token_missing_from_the_report_fails, test_a_structural_member_is_not_required | RED FAILED (failures=2) | AssertionError: ValueError not raised |
| C20-every-method-eligible | `csharp_join.py` | test_a_method_with_no_maintained_point_is_not_required, test_each_maintained_method_is_read_by_its_token_with_its_lines_and_branches | RED FAILED (failures=1, errors=1) | ValueError: Missing physical token coverage: [100663299, 100 |
| C21-structural-still-required | `csharp_join.py` | test_a_structural_member_is_not_required | RED FAILED (errors=1) | ValueError: Missing physical token coverage: [100663298] |
| C22-structural-token-dropped | `csharp_join.py` | test_a_structural_member_is_not_required | RED FAILED (failures=1) | AssertionError: Items in the first set but not the second: |
| C23-branch-hits-lost | `csharp_join.py` | test_each_maintained_method_is_read_by_its_token_with_its_lines_and_branches | RED FAILED (failures=1) | AssertionError: Lists differ: [(7, 3, 0), (8, 3, 1)] != [(7, |
| J01-other-origins-counted | `csharp_join.py` | test_only_maintained_points_count_and_other_origins_are_excluded_by_origin | RED FAILED (errors=1) | ValueError: Maintained PDB document absent from source inven |
| J02-mixed-origin-ok | `csharp_join.py` | test_a_method_mixing_a_maintained_point_with_another_origin_is_a_measurement_error | SURVIVED OK |  |
| J03-checksum-unchecked | `csharp_join.py` | test_a_maintained_document_must_still_match_its_pdb_checksum | RED FAILED (failures=2) | AssertionError: ValueError not raised |
| J04-sha1-unsupported | `csharp_join.py` | test_a_maintained_document_must_still_match_its_pdb_checksum | RED FAILED (errors=1) | ValueError: Unsupported PDB checksum algorithm: ('src/A.cs', |
| J05-body-owner-unnamed | `csharp_join.py` | test_each_point_and_branch_goes_to_the_member_whose_emitted_body_owns_it | RED FAILED (failures=1) | AssertionError: Items in the first set but not the second: |
| J06-body-branches-lost | `csharp_join.py` | test_each_point_and_branch_goes_to_the_member_whose_emitted_body_owns_it | RED FAILED (failures=1) | AssertionError: Tuples differ: ({'3': 2}, [('3', 0), ('3', 1 |
| J07-constructor-as-normal | `csharp_join.py` | test_a_field_initializer_goes_with_its_constructor | RED FAILED (errors=1) | ValueError: Missing or ambiguous source owner: src/B.cs:2:8 |
| J08-constructor-order-empty | `csharp_join.py` | test_a_field_initializer_goes_with_its_constructor | RED FAILED (failures=1) | AssertionError: Lists differ: [['B.x'], ['B..ctor']] != [] |
| J09-declared-anchor-ignored | `csharp_join.py` | test_a_lambda_owns_its_own_body_and_a_member_that_is_one_lambda_owns_its_emitted_body | RED FAILED (errors=1) | ValueError: Authored methods absent from emitted coverage jo |
| J10-span-end-inclusive | `positions.py` | test_a_point_on_a_members_end_column_is_outside_it | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| J11-semantic-mismatch-ok | `csharp_join.py` | test_an_owner_the_join_cannot_explain_stops_it | RED FAILED (failures=2) | AssertionError: ValueError not raised |
| J12-ambiguous-owner-first | `csharp_join.py` | test_an_owner_the_join_cannot_explain_stops_it | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| J13-duplicate-declared-ok | `csharp_join.py` | test_an_owner_the_join_cannot_explain_stops_it | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| J14-structural-counted | `csharp_join.py` | test_a_records_synthesized_getter_and_copy_constructor_are_audited_and_not_counted | RED FAILED (errors=1) | ValueError: Missing physical method coverage: System.Int32 R |
| J15-uncovered-member-ok | `csharp_join.py` | test_a_join_that_cannot_account_for_every_point_stops | RED FAILED (errors=1) | KeyError: 'System.Void A::N()' |
| J16-absent-point-ok | `csharp_join.py` | test_a_join_that_cannot_account_for_every_point_stops | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| J17-unmapped-author-ok | `csharp_join.py` | test_a_join_that_cannot_account_for_every_point_stops | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C24-branch-origin-line-moved | `csharp_join.py` | test_each_maintained_method_is_read_by_its_token_with_its_lines_and_branches | RED FAILED (failures=1) | AssertionError: Lists differ: [(7, 3, 0), (8, 3, 1)] != [(7, |
| C24j-branch-origin-line-moved | `csharp_join.py` | test_each_point_and_branch_goes_to_the_member_whose_emitted_body_owns_it | RED FAILED (failures=1) | AssertionError: Tuples differ: ({'3': 2}, [('3', 0), ('3', 1 |
| C25-native-cc-kept | `csharp_join.py` | test_the_report_carries_no_native_complexity_of_its_own | RED FAILED (failures=1) | AssertionError: Items in the second set but not the first: |
| C26-file-without-uid-ok | `csharp_join.py` | test_each_report_file_must_be_a_pdb_document_once | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C27-branch-owned-by-line-alone | `csharp_join.py` | test_each_branch_point_must_be_complete_owned_and_its_uspid_new_in_the_module | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| C28-sequences-deduplicated-by-line | `csharp_join.py` | test_distinct_sequence_points_on_one_line_are_one_line_at_its_highest_visit_count | RED FAILED (errors=1) | ValueError: Duplicate sequence identity for token 100663298 |
| J18-containing-declaration-dropped | `csharp_join.py` | test_an_expression_bodied_property_is_owned_inside_its_containing_declaration | RED FAILED (errors=1) | ValueError: Missing or ambiguous source owner: Services/Samp |
| J19-coverage-before-structural | `csharp_join.py` | test_a_records_synthesized_getter_and_copy_constructor_are_audited_and_not_counted | RED FAILED (errors=1) | ValueError: Missing physical method coverage: System.Int32 R |
| J24-overlap-for-containment | `csharp_join.py` | test_an_expression_bodied_property_is_owned_inside_its_containing_declaration | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| J25-copy-constructor-needs-coverage | `csharp_join.py` | test_a_records_synthesized_getter_and_copy_constructor_are_audited_and_not_counted | RED FAILED (errors=1) | ValueError: Missing physical method coverage: System.Void R: |
| J20-generated-flag-excuses | `csharp_join.py` | test_a_generated_member_without_source_behavior_is_never_excused | RED FAILED (failures=2) | AssertionError: ValueError not raised |
| J21-name-excuses | `csharp_join.py` | test_a_generated_member_without_source_behavior_is_never_excused | RED FAILED (failures=2) | AssertionError: ValueError not raised |
| J22-hidden-method-by-origin | `csharp_join.py` | test_a_method_with_no_visible_point_is_accounted_without_an_origin | RED FAILED (failures=1) | AssertionError: 'origins' unexpectedly found in {'identity': |
| J23-mixed-method-filtered | `csharp_join.py` | test_a_method_mixing_a_maintained_point_with_another_origin_is_a_measurement_error | RED FAILED (failures=1) | AssertionError: ValueError not raised |
