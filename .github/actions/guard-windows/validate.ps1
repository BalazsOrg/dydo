$classes = @(-split $env:GUARD_CLASSES)
$problems = [System.Collections.Generic.List[string]]::new()
if ($env:TEST_OUTCOME -ne 'success') { $problems.Add("dotnet test outcome is '$env:TEST_OUTCOME'") }
if (-not (Test-Path -LiteralPath $env:GUARD_TRX)) {
  $problems.Add("No test results at $env:GUARD_TRX")
} else {
  $trx = [xml](Get-Content -Raw -LiteralPath $env:GUARD_TRX)
  $ns = [System.Xml.XmlNamespaceManager]::new($trx.NameTable)
  $ns.AddNamespace('t', 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010')
  $definitions = @($trx.SelectNodes('//t:TestDefinitions/t:UnitTest', $ns))
  $classOf = @{}
  foreach ($test in $definitions) {
    $method = $test.SelectSingleNode('t:TestMethod', $ns)
    $classOf[$test.id] = $method.className
  }
  $results = @($trx.SelectNodes('//t:Results/t:UnitTestResult', $ns))
  if ($results.Count -eq 0) { $problems.Add('The selection produced zero results') }
  foreach ($result in $results | Where-Object outcome -ne 'Passed') {
    $problems.Add("$($result.testName) is $($result.outcome), not Passed")
  }
  foreach ($class in $classes) {
    $count = @($results | Where-Object { $classOf[$_.testId] -eq $class }).Count
    Write-Host ("{0,5} {1}" -f $count, $class)
    if ($count -eq 0) { $problems.Add("$class produced zero results") }
  }
  if ($definitions.Count -ne $results.Count) {
    $problems.Add("The TRX defines $($definitions.Count) tests but has $($results.Count) results")
  }
  # The counters must exist and agree with the results read, so a truncated TRX cannot pass.
  $counters = $trx.SelectSingleNode('//t:ResultSummary/t:Counters', $ns)
  if ($null -eq $counters) {
    $problems.Add('The TRX has no ResultSummary/Counters')
  } else {
    Write-Host "TRX counters: total $($counters.total), passed $($counters.passed), failed $($counters.failed), notExecuted $($counters.notExecuted)"
    if ($counters.total -ne $counters.passed) {
      $problems.Add("TRX counters show total $($counters.total) but passed $($counters.passed)")
    }
    if ($counters.total -ne "$($results.Count)") {
      $problems.Add("TRX counters show total $($counters.total) but the TRX has $($results.Count) results")
    }
  }
}
foreach ($problem in $problems) { Write-Host "::error::$problem" }
if ($problems.Count -gt 0) { exit 1 }
