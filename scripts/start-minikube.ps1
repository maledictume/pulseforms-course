param([switch]$WithElk)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/docker-engine.ps1"
foreach ($tool in 'docker.exe','kubectl.exe','minikube.exe') {
    if (!(Get-Command $tool -ErrorAction SilentlyContinue)) { throw "Install $tool and add it to PATH." }
}
Ensure-LauncherDockerEngine -DockerPath (Get-Command docker.exe).Source
if (Get-NetTCPConnection -LocalPort 8080 -State Listen -ErrorAction SilentlyContinue) {
    throw 'Port 8080 is busy. Stop the Compose website before starting minikube.'
}
$memory = if ($WithElk) { 8192 } else { 4096 }
minikube start -p pulseforms --driver=docker --memory=$memory
if ($LASTEXITCODE) { throw 'Minikube startup failed.' }
& "$PSScriptRoot/deploy-minikube.ps1"
if ($WithElk) {
    kubectl --context pulseforms -n pulseforms apply -k "$PSScriptRoot/../infra/k8s/elk"
    if ($LASTEXITCODE) { throw 'ELK deployment failed.' }
    foreach ($resource in 'deployment/elasticsearch','deployment/logstash','deployment/kibana','daemonset/filebeat') {
        kubectl --context pulseforms -n pulseforms rollout status $resource --timeout=2400s
        if ($LASTEXITCODE) { throw "ELK rollout failed: $resource" }
    }
}
kubectl --context pulseforms -n pulseforms get pods
Write-Host 'Open http://localhost:8080 and keep this window open.'
kubectl --context pulseforms -n pulseforms port-forward service/web 8080:80
exit $LASTEXITCODE
