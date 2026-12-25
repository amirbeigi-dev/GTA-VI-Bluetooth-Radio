function Wait-Async($operation, [type]$resultType) {
    $methods = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
        $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1
    }
    if ($resultType) {
        $method = $methods | Where-Object { $_.IsGenericMethodDefinition -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1
        $method = $method.MakeGenericMethod($resultType)
    } else {
        $method = $methods | Where-Object { !$_.IsGenericMethod -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction' } | Select-Object -First 1
    }
    $task = $method.Invoke($null,@($operation))
    if (!$task.Wait(20000)) { throw 'Bluetooth timed out' }
    if ($resultType) { return ,$task.GetAwaiter().GetResult() }
    $task.GetAwaiter().GetResult() | Out-Null
}
