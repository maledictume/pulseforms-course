param(
    [Parameter(Mandatory=$true)][string]$RegistryPrefix,
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-f]{40}$')][string]$Revision,
    [string]$Profile='pulseforms'
)
$ErrorActionPreference='Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
function Check-Exit { if($LASTEXITCODE -ne 0) { throw 'Deployment command failed.' } }
function Set-ConfigMap([string]$Name,[string]$File) {
    $manifest=& kubectl --context $Profile -n pulseforms create configmap $Name --from-file=$File --dry-run=client -o yaml
    Check-Exit
    $manifest | kubectl --context $Profile apply -f -
    Check-Exit
}
if([string]::IsNullOrWhiteSpace($env:PULSEFORMS_ENV)) { throw 'PULSEFORMS_ENV GitHub secret is required.' }
if([string]::IsNullOrWhiteSpace($env:GH_TOKEN)) { throw 'The pipeline package token is required.' }
$secretFile=Join-Path ([IO.Path]::GetTempPath()) ('pulseforms-'+[Guid]::NewGuid().ToString('N')+'.env')
try {
    [IO.File]::WriteAllText($secretFile,$env:PULSEFORMS_ENV,[Text.UTF8Encoding]::new($false))
    minikube --profile $Profile status; Check-Exit
    kubectl --context $Profile apply -f infra/k8s/namespace.yaml; Check-Exit
    $secret=& kubectl --context $Profile -n pulseforms create secret generic pulseforms-secrets --from-env-file=$secretFile --dry-run=client -o yaml
    Check-Exit
    $secret | kubectl --context $Profile apply -f -; Check-Exit
    $secret=$null
    Set-ConfigMap 'postgres-init' '01-init.sh=infra/postgres/init.sh'
    Set-ConfigMap 'prometheus-config' 'prometheus.yml=infra/observability/prometheus-k8s.yml'
    $env:GH_TOKEN | docker login ghcr.io --username $env:GITHUB_ACTOR --password-stdin; Check-Exit
    $services=@('api','worker','realtime','web')
    foreach($service in $services) {
        $image="${RegistryPrefix}/${service}:${Revision}"
        docker pull $image; Check-Exit
        minikube --profile $Profile image load $image --overwrite=true; Check-Exit
    }
    $overlay=Join-Path (Get-Location) 'artifacts/deploy'
    New-Item -ItemType Directory -Path $overlay -Force | Out-Null
    $manifest=@('apiVersion: kustomize.config.k8s.io/v1beta1','kind: Kustomization','resources:','  - ../../infra/k8s','images:')
    foreach($service in $services) {
        $manifest+=@("  - name: pulseforms-${service}:local","    newName: ${RegistryPrefix}/${service}","    newTag: ${Revision}")
    }
    [IO.File]::WriteAllLines((Join-Path $overlay 'kustomization.yaml'),$manifest,[Text.UTF8Encoding]::new($false))
    # Apply the tested SHA references once, after preloading. Never briefly roll back to :local images.
    kubectl --context $Profile apply -k $overlay; Check-Exit
    foreach($service in @($services) + @('grafana')) { kubectl --context $Profile -n pulseforms rollout status "deployment/$service" --timeout=300s; Check-Exit }
    kubectl --context $Profile -n pulseforms rollout status statefulset/postgres --timeout=300s; Check-Exit
    kubectl --context $Profile -n pulseforms rollout status statefulset/rabbitmq --timeout=300s; Check-Exit
    $forward=Start-Process kubectl -ArgumentList @('--context',$Profile,'-n','pulseforms','port-forward','service/web','19080:80') -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $overlay 'port-forward.log') -RedirectStandardError (Join-Path $overlay 'port-forward-error.log')
    try {
        $ready=$false
        for($attempt=0;$attempt -lt 30;$attempt++) {
            try { $null=Invoke-WebRequest 'http://localhost:19080/health/ready' -TimeoutSec 2; $ready=$true; break } catch { Start-Sleep -Seconds 1 }
        }
        if(-not $ready) { throw 'Post-deployment readiness failed.' }
        & ./scripts/smoke.ps1 -BaseUrl 'http://localhost:19080' -EnvFile $secretFile -Origin 'http://localhost:8080'
    }
    finally { if(-not $forward.HasExited) { Stop-Process -Id $forward.Id } }
    Write-Output "Deployed tested revision $Revision to $Profile."
}
finally {
    if(Test-Path -LiteralPath $secretFile) { Remove-Item -LiteralPath $secretFile -Force }
    $env:PULSEFORMS_ENV=$null
}
