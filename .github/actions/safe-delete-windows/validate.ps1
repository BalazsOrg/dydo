$trx = [xml](Get-Content -Raw -LiteralPath TestResults/safe-delete-windows/safe-delete-windows.trx)
$ns = [System.Xml.XmlNamespaceManager]::new($trx.NameTable)
$ns.AddNamespace('t', 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010')
$results = @($trx.SelectNodes('//t:Results/t:UnitTestResult', $ns))
$counters = $trx.SelectSingleNode('//t:ResultSummary/t:Counters', $ns)
if ($results.Count -eq 0 -or $null -eq $counters -or $counters.total -ne $counters.passed -or $counters.total -ne "$($results.Count)") {
  throw 'Archive guard native discovery/results must be nonzero and every test must pass'
}
if (@($results | Where-Object outcome -ne 'Passed').Count -ne 0) { throw 'A native proof failed or skipped' }
$definitions = @($trx.SelectNodes('//t:TestDefinitions/t:UnitTest/t:TestMethod', $ns))
foreach ($class in (-split $env:ARCHIVE_CLASSES)) {
  if (@($definitions | Where-Object { $_.className.EndsWith(".$class") }).Count -eq 0) { throw "Missing native class $class" }
}
foreach ($receipt in Get-ChildItem DynaDocs.Tests/coverage/results/run-*/result.json) {
  $value = Get-Content -Raw -LiteralPath $receipt.FullName | ConvertFrom-Json
  if ($value.memoryCap.state -ne 'enforced') { throw "Memory cap unavailable: $($receipt.FullName)" }
}
