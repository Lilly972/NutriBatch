$ErrorActionPreference = "Stop"

$requiredVariables = @(
    "KEYCLOAK_ADMIN",
    "KEYCLOAK_ADMIN_PASSWORD",
    "NUTRIBATCH_USER_PASSWORD",
    "NUTRIBATCH_ADMIN_PASSWORD"
)

foreach ($name in $requiredVariables) {
    if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($name))) {
        throw "La variable d'environnement $name doit être définie."
    }
}

$baseUrl = $env:KEYCLOAK_URL
if ([string]::IsNullOrWhiteSpace($baseUrl)) {
    $baseUrl = "https://localhost:8090"
}
$baseUrl = $baseUrl.TrimEnd("/")

$tokenResponse = Invoke-RestMethod `
    -Uri "$baseUrl/realms/master/protocol/openid-connect/token" `
    -Method Post `
    -ContentType "application/x-www-form-urlencoded" `
    -Body @{
        client_id = "admin-cli"
        grant_type = "password"
        username = $env:KEYCLOAK_ADMIN
        password = $env:KEYCLOAK_ADMIN_PASSWORD
    }
$headers = @{ Authorization = "Bearer $($tokenResponse.access_token)" }

$accounts = @(
    @{ Username = "user@nutribatch.fr"; Password = $env:NUTRIBATCH_USER_PASSWORD },
    @{ Username = "admin@nutribatch.fr"; Password = $env:NUTRIBATCH_ADMIN_PASSWORD }
)

foreach ($account in $accounts) {
    $username = [Uri]::EscapeDataString($account.Username)
    $matches = Invoke-RestMethod `
        -Uri "$baseUrl/admin/realms/nutribatch/users?username=$username&exact=true" `
        -Headers $headers
    if (@($matches).Count -ne 1) {
        throw "Le compte $($account.Username) est absent ou ambigu dans le realm NutriBatch."
    }
    $credential = @{
        type = "password"
        value = $account.Password
        temporary = $false
    } | ConvertTo-Json
    Invoke-RestMethod `
        -Uri "$baseUrl/admin/realms/nutribatch/users/$($matches[0].id)/reset-password" `
        -Method Put `
        -Headers $headers `
        -ContentType "application/json" `
        -Body $credential
    Write-Host "Mot de passe configuré pour $($account.Username)."
}
