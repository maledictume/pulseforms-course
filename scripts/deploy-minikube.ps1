param([switch]$SkipBuild, [string]$Profile="pulseforms")
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
& "$PSScriptRoot/init.ps1"
function Check-Exit { if ($LASTEXITCODE -ne 0) { throw 'A deployment command failed.' } }
minikube --profile $Profile status; Check-Exit
if (-not $SkipBuild) {
  foreach ($service in @('Api','Worker','Realtime')) { docker build --build-arg "SERVICE=$service" -t "pulseforms-$($service.ToLowerInvariant()):local" .; Check-Exit }
  docker build -t pulseforms-web:local ./web; Check-Exit
}
foreach ($image in @('api','worker','realtime','web')) { minikube --profile $Profile image load --overwrite=true "pulseforms-${image}:local"; Check-Exit }
kubectl --context $Profile apply -f infra/k8s/namespace.yaml; Check-Exit
kubectl --context $Profile -n pulseforms create secret generic pulseforms-secrets --from-env-file=.env --dry-run=client -o yaml | kubectl --context $Profile apply -f -; Check-Exit
kubectl --context $Profile -n pulseforms create configmap postgres-init --from-file=01-init.sh=infra/postgres/init.sh --dry-run=client -o yaml | kubectl --context $Profile apply -f -; Check-Exit
kubectl --context $Profile -n pulseforms create configmap prometheus-config --from-file=prometheus.yml=infra/observability/prometheus-k8s.yml --dry-run=client -o yaml | kubectl --context $Profile apply -f -; Check-Exit
kubectl --context $Profile apply -k infra/k8s/; Check-Exit
kubectl --context $Profile -n pulseforms rollout restart deployment/api deployment/worker deployment/realtime deployment/web; Check-Exit
foreach ($service in @('api','worker','realtime','web','grafana')) { kubectl --context $Profile -n pulseforms rollout status "deployment/$service" --timeout=300s; Check-Exit }
Write-Output 'Start port forwarding: kubectl --context $Profile -n pulseforms port-forward service/web 8080:80'

