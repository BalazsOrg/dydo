---
area: project
type: reference
---

# DYD-3403 - GateMetrics producer rebuild, red-check plants

The plant table of [the GateMetrics producer rebuild record](./dyd-1741-test-tooling-gatemetrics.md), kept
apart for size. Every row comes from one fresh run of the driver (kept out of the repository) on `3052de341`,
the round-2 fix. For each plant the driver:

1. checks each edit's old text occurs exactly once;
2. applies the edit;
3. runs the named rows with `python3.14 -m unittest discover -s DynaDocs.Tests/coverage/tests -p <file> -k <name>`
   under `systemd-run --user --scope -p MemoryMax=8G -p MemorySwapMax=0`, and the rows build the planted
   producer from source;
4. keeps the raw log (`/tmp/dyd3403/results-r7/<plant>.log`);
5. restores the bytes and asserts their SHA-256.

A plant whose producer does not build counts as BROKEN, never as RED. Before the plants run, the driver lists
every test method no plant names; the list was empty. After the run the area passed again, 29 of 29.

Prefixes:
- **K** plants change one policy-CC node kind each (`SourceMetrics.cs`). K01-K17 drop a listed kind; K18
  counts a catch clause, a construct the list omits.
- **N** plants cover the callable boundaries, nested callables' identities and cognitive complexity, the
  top-level member's body and span, identities, parameters and modes (`SourceMetrics.cs`, `Program.cs`).
- **O** plants cover origins (`ProjectMetrics.cs`).
- **A** plants cover the assembly facts: PDB, hashes, MVID, MethodDef tokens, signatures and columns
  (`AssemblyMetrics.cs`, `ProjectMetrics.cs`).
- **I** plants cover the behaviour and identity facts (`SourceBehavior.cs`, `MethodIdentity.cs`,
  `AssemblyMetrics.cs`).
- **F** plants change the fixture itself (`gatemetrics_fixtures.py`). F01 drops the shadow of
  `Directory.Packages.props`; F02 drops `-noAutoResponse` from every fixture restore and build; F03 drops it
  from fixture builds only.

Results: 68 of 68 are RED.

Round 2 (DYD-3435) added F02 and F03, the reviewer's counterexample: an ancestor `Directory.Build.rsp` that
redirects a fixture's output and binary log to a sentinel. F02 fails on the restore writing outside, F03 on the
build.

Round 1 (DYD-3425) added A04-A07, N14-N19, I09, I10, O09-O11 and F01, one per counterexample it proposed.
Two of them were reworked once in that round:
- **I09** first duplicated only the first initializer fragment, which is not one of the partial class's, and
  survived. It now emits every initializer twice, the realistic per-owner duplication.
- **O09**'s anchor first matched two places, and the driver stopped before planting it; its anchor now names
  the one in `SourceIdentity`.

Three plants were reworked once before round 0's run:
- **A01** first survived. A missing PDB is refused three times: by the existence check, by Cecil's symbol
  read and by the PDB hash. A01 now makes the PDB optional at all three, the realistic regression, and the
  row fails on exit 0.
- **A03** first did not build. It now tolerates a null compilation, and the row fails on the producer
  crashing (exit -6) instead of exiting 2.
- **O06** stands in for a missing assets file: it falls back to the package folder.

| Plant | Planted in | Rows | Result | First failure |
|---|---|---|---|---|
| K01-if | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K02-conditional | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K03-for | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K04-foreach | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K05-foreach-variable | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K06-while | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K07-do | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K08-case | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K09-default | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K10-arm | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K11-and | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K12-or | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K13-coalesce | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K14-coalesce-assign | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K15-conditional-access | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K16-and-pattern | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K17-or-pattern | `SourceMetrics.cs` | test_each_listed_node_kind_adds_one | RED FAILED (failures=1) | AssertionError: 2 != 1 |
| K18-catch-counted | `SourceMetrics.cs` | test_a_construct_the_list_omits_adds_nothing | RED FAILED (failures=1) | AssertionError: {'Plain': 1, 'Filtered': 2} != {'Plain': 2,  |
| N01-nested-callable-entered | `SourceMetrics.cs` | test_a_nested_callable_is_measured_on_its_own_control_flow | RED FAILED (failures=1) | AssertionError: {'M': 1, 'L': 2, '<lambda>': 2} != {'M': 3,  |
| N02-accessor-not-callable | `SourceMetrics.cs` | test_accessors_and_expression_bodied_members_are_each_measured | RED FAILED (failures=1) | AssertionError: Lists differ: [('GetAccessorDeclaration', 2) |
| N03-property-not-callable | `SourceMetrics.cs` | test_accessors_and_expression_bodied_members_are_each_measured | RED FAILED (failures=1) | AssertionError: Lists differ: [('Ge[18 chars]on', 2), ('Prop |
| N04-indexer-not-callable | `SourceMetrics.cs` | test_accessors_and_expression_bodied_members_are_each_measured | RED FAILED (failures=1) | AssertionError: Lists differ: [('Ge[18 chars]on', 2), ('Prop |
| N05-local-function-not-callable | `SourceMetrics.cs` | test_a_nested_callable_is_measured_on_its_own_control_flow | RED FAILED (failures=1) | AssertionError: 3 != 2 |
| N06-lambda-not-callable | `SourceMetrics.cs` | test_a_nested_callable_is_measured_on_its_own_control_flow | RED FAILED (failures=1) | AssertionError: 3 != 2 |
| N07-top-level-dropped | `SourceMetrics.cs` | test_top_level_statements_are_one_synthetic_main_member | RED FAILED (errors=1) | ValueError: not enough values to unpack (expected 1, got 0) |
| N08-cognitive-is-policy-cc | `SourceMetrics.cs` | test_cognitive_complexity_is_sonars_metric | RED FAILED (failures=1) | AssertionError: {'R': 2, 'S': 1, 'B': 2, 'N': 3} != {'R': 2, |
| N09-malformed-accepted | `Program.cs` | test_malformed_source_fails_without_partial_facts | RED FAILED (failures=1) | AssertionError: Tuples differ: (2, '') != (0, '{"methods":[] |
| N10-identity-without-span | `SourceMetrics.cs` | test_overloads_and_same_short_types_keep_distinct_identities_and_counts | RED FAILED (failures=1) | AssertionError: 4 != 3 |
| N11-parameters-uncounted | `SourceMetrics.cs` | test_overloads_and_same_short_types_keep_distinct_identities_and_counts | RED FAILED (failures=1) | AssertionError: Lists differ: [(1, False), (1, False), (1, F |
| N12-constructor-flag-lost | `SourceMetrics.cs` | test_overloads_and_same_short_types_keep_distinct_identities_and_counts | RED FAILED (failures=1) | AssertionError: Lists differ: [(1, False), (1, False), (1, F |
| N13-shadow-mode-exposed | `Program.cs` | test_an_unknown_mode_exits_2_without_facts | RED FAILED (failures=1) | AssertionError: Tuples differ: (2, '') != (0, '{}') |
| O01-obj-as-prefix | `ProjectMetrics.cs` | test_each_document_is_classified_by_its_origin_with_its_identity, test_only_maintained_documents_are_measured_sources | RED FAILED (failures=2) | AssertionError: Items in the first set but not the second: |
| O02-obj-ignored | `ProjectMetrics.cs` | test_each_document_is_classified_by_its_origin_with_its_identity | RED FAILED (failures=1) | AssertionError: Items in the first set but not the second: |
| O03-generated-by-suffix | `ProjectMetrics.cs` | test_only_maintained_documents_are_measured_sources | RED FAILED (failures=1) | AssertionError: Lists differ: ['Asy[42 chars]tialA.cs', 'Par |
| O04-package-identity-without-version | `ProjectMetrics.cs` | test_each_document_is_classified_by_its_origin_with_its_identity | RED FAILED (failures=1) | AssertionError: {'/tm[23 chars]kxb7/subject/Async.cs': 'Asyn |
| O05-any-library-accepted | `ProjectMetrics.cs` | test_a_document_of_no_known_origin_exits_2_naming_its_url | RED FAILED (failures=1) | AssertionError: Tuples differ: (2, '') != (0, '{"assembly_na |
| O06-unrestored-falls-back | `ProjectMetrics.cs` | test_a_document_of_no_known_origin_exits_2_naming_its_url | RED FAILED (failures=1) | AssertionError: Tuples differ: (2, '') != (0, '{"assembly_na |
| O07-url-unnamed | `ProjectMetrics.cs` | test_a_document_of_no_known_origin_exits_2_naming_its_url | RED FAILED (failures=3) | AssertionError: False is not true : PDB source outside inven |
| O08-generated-measured | `ProjectMetrics.cs` | test_only_maintained_documents_are_measured_sources | RED FAILED (failures=1) | AssertionError: Lists differ: ['Asy[81 chars] 'objective/Nam |
| A01-pdb-optional | `AssemblyMetrics.cs` | test_an_assembly_without_its_portable_pdb_exits_2 | RED FAILED (failures=1) | AssertionError: Tuples differ: (2, '') != (0, '{"assembly_na |
| A02-assembly-hash-is-pdb | `AssemblyMetrics.cs` | test_the_assembly_facts_name_the_exact_assembly_and_pdb | RED FAILED (failures=1) | AssertionError: Tuples differ: ('e94338ace8569f3731f7b441294 |
| A03-compilation-null-tolerated | `ProjectMetrics.cs` | test_a_producer_missing_its_csharp_workspace_service_exits_2 | RED FAILED (failures=1) | AssertionError: Tuples differ: (2, '') != (-6, '') |
| I01-one-initializer-owned | `SourceBehavior.cs` | test_field_initializers_are_owned_once_by_each_constructor_that_runs_them | RED FAILED (failures=1) | AssertionError: Lists differ: ['PartialA.cs', 'PartialB.cs'] |
| I02-initializers-uncounted | `SourceBehavior.cs` | test_field_initializers_are_owned_once_by_each_constructor_that_runs_them, test_a_records_base_arguments_are_a_constructor_clause | RED FAILED (failures=2) | AssertionError: 2 != 1 |
| I03-record-clause-dropped | `SourceBehavior.cs` | test_a_records_base_arguments_are_a_constructor_clause | RED FAILED (failures=1) | AssertionError: False is not true |
| I04-auto-accessor-declared | `SourceBehavior.cs` | test_an_auto_property_accessor_is_structural_and_an_explicit_one_is_not | RED FAILED (failures=1) | AssertionError: False is not true |
| I05-dynamic-named-dynamic | `MethodIdentity.cs` | test_every_declared_member_key_is_an_emitted_key | RED FAILED (failures=1) | AssertionError: False is not true |
| I06-conversion-return-dropped | `MethodIdentity.cs` | test_every_declared_member_key_is_an_emitted_key | RED FAILED (failures=1) | AssertionError: 9 != 8 |
| I07-nested-generic-position | `MethodIdentity.cs` | test_every_declared_member_key_is_an_emitted_key | RED FAILED (failures=1) | AssertionError: False is not true |
| A04-mvid-empty | `AssemblyMetrics.cs` | test_the_module_mvid_and_every_methoddef_token_are_the_assemblys_own | RED FAILED (failures=1) | AssertionError: '91ca2e09-e4a5-4251-8a24-4a783183c7ec' != '0 |
| A05-token-without-table | `AssemblyMetrics.cs` | test_the_module_mvid_and_every_methoddef_token_are_the_assemblys_own | RED FAILED (failures=1) | AssertionError: Lists differ: [100663297, 100663298, 1006632 |
| A06-signature-types-changed | `AssemblyMetrics.cs` | test_each_emitted_signature_is_the_sources_own | RED FAILED (failures=1) | AssertionError: False is not true : {'System.Int32 Conv::op_ |
| A07-columns-one-based | `AssemblyMetrics.cs` | test_points_carry_the_sources_own_spans | RED FAILED (failures=3) | AssertionError: Lists differ: [(1, 50, 1, 51)] != [(1, 51, 1 |
| N14-legacy-assembly-accepted | `Program.cs` | test_the_retired_invocations_exit_2_against_a_real_assembly | RED FAILED (failures=1) | AssertionError: Tuples differ: (2, '') != (0, '{"assembly_na |
| N15-full-shadow-accepted | `Program.cs` | test_the_retired_invocations_exit_2_against_a_real_assembly | RED FAILED (failures=1) | AssertionError: Tuples differ: (2, '') != (0, '{}') |
| N16-nested-cognitive-zero | `SourceMetrics.cs` | test_a_nested_callable_has_its_own_identity_and_sonar_cognitive_complexity | RED FAILED (failures=1) | AssertionError: {'L': 2, '<lambda>': 2} != {'L': 0, '<lambda |
| N17-nested-identity-shared | `SourceMetrics.cs` | test_a_nested_callable_has_its_own_identity_and_sonar_cognitive_complexity, test_a_nested_callable_is_measured_on_its_own_control_flow | RED FAILED (failures=2) | AssertionError: 2 != 1 |
| N18-top-level-first-statement-body | `SourceMetrics.cs` | test_top_level_statements_are_one_synthetic_main_member | RED FAILED (failures=1) | AssertionError: Tuples differ: ('<Main>$', 1, 3, 3, 2) != (' |
| N19-top-level-first-statement-span | `SourceMetrics.cs` | test_top_level_statements_are_one_synthetic_main_member | RED FAILED (failures=1) | AssertionError: Tuples differ: ('<Main>$', 1, 3, 3, 2) != (' |
| I09-initializer-emitted-twice | `SourceBehavior.cs` | test_field_initializers_are_owned_once_by_each_constructor_that_runs_them | RED FAILED (failures=1) | AssertionError: Lists differ: ['PartialA.cs', 'PartialB.cs'] |
| I10-delegating-owner-substituted | `SourceBehavior.cs` | test_field_initializers_are_owned_once_by_each_constructor_that_runs_them | RED FAILED (failures=2) | AssertionError: Lists differ: ['Shared::.ctor`0(System.Boole |
| O09-existence-required | `ProjectMetrics.cs` | test_origin_ignores_disk_existence_and_finds_an_obj_segment_anywhere | RED FAILED (failures=1) | AssertionError: 0 != 2 : PDB source outside inventory root:  |
| O10-obj-first-segment-only | `ProjectMetrics.cs` | test_origin_ignores_disk_existence_and_finds_an_obj_segment_anywhere | RED FAILED (failures=1) | AssertionError: Items in the first set but not the second: |
| O11-package-by-layout-only | `ProjectMetrics.cs` | test_a_package_layout_outside_the_locked_package_folders_is_no_package | RED FAILED (failures=1) | AssertionError: Tuples differ: (2, '') != (0, '{"assembly_na |
| F01-central-package-file-unshadowed | `gatemetrics_fixtures.py` | test_an_ancestors_central_package_file_cannot_move_a_fixtures_output | RED FAILED (failures=1) | AssertionError: True is not false : the build wrote outside  |
| F02-response-file-read | `gatemetrics_fixtures.py` | test_an_ancestors_response_file_cannot_move_a_fixtures_restore_or_build | RED FAILED (failures=1) | AssertionError: True is not false : the restore wrote outsid |
| F03-response-file-read-by-build | `gatemetrics_fixtures.py` | test_an_ancestors_response_file_cannot_move_a_fixtures_restore_or_build | RED FAILED (failures=1) | AssertionError: True is not false : the build wrote outside  |
| I08-kickoff-lost | `AssemblyMetrics.cs` | test_an_async_method_names_its_kickoff_and_side_by_side_lambdas_keep_their_own_points | RED FAILED (failures=1) | AssertionError: Lists differ: ['System.Threading.Tasks.Task` |
