// StayDesk on Azure: App Service (Linux, .NET 10) + Azure Database for MySQL Flexible Server
// + Key Vault (secrets, read by the app's managed identity) + Application Insights.
//
// Not deployed. To deploy into your own subscription:
//   az group create -n rg-staydesk -l westeurope
//   az deployment group create -g rg-staydesk -f infra/azure/main.bicep \
//     -p mysqlAdminPassword=<strong-password> assistantApiKey=<key-or-empty>

@description('Azure region for every resource.')
param location string = resourceGroup().location

@description('Short name used to derive resource names.')
@maxLength(12)
param appName string = 'staydesk'

param mysqlAdminLogin string = 'staydeskadmin'

@secure()
param mysqlAdminPassword string

@secure()
@description('Key for the OpenAI-compatible assistant endpoint. Leave empty to run without the assistant.')
param assistantApiKey string = ''

@description('OpenAI-compatible endpoint, e.g. an Azure OpenAI resource: https://<name>.openai.azure.com/openai/v1')
param assistantEndpoint string = 'https://api.groq.com/openai/v1'

param assistantModel string = 'llama-3.3-70b-versatile'

var suffix = uniqueString(resourceGroup().id)
var databaseName = 'staydesk'
var keyVaultSecretsUserRole = '4633458b-17de-408a-b874-0445c86b69e6'

resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'log-${appName}-${suffix}'
  location: location
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
  }
}

resource insights 'Microsoft.Insights/components@2020-02-02' = {
  name: 'appi-${appName}-${suffix}'
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logs.id
  }
}

resource mysql 'Microsoft.DBforMySQL/flexibleServers@2023-12-30' = {
  name: 'mysql-${appName}-${suffix}'
  location: location
  sku: {
    name: 'Standard_B1ms'
    tier: 'Burstable'
  }
  properties: {
    version: '8.0.21'
    administratorLogin: mysqlAdminLogin
    administratorLoginPassword: mysqlAdminPassword
    storage: { storageSizeGB: 20 }
    backup: {
      backupRetentionDays: 7
      geoRedundantBackup: 'Disabled'
    }
  }
}

resource database 'Microsoft.DBforMySQL/flexibleServers/databases@2023-12-30' = {
  parent: mysql
  name: databaseName
  properties: {
    charset: 'utf8mb4'
    collation: 'utf8mb4_0900_ai_ci'
  }
}

// 0.0.0.0 lets Azure services (the App Service) reach the server. Use VNet integration for production.
resource allowAzure 'Microsoft.DBforMySQL/flexibleServers/firewallRules@2023-12-30' = {
  parent: mysql
  name: 'AllowAzureServices'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

resource vault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: 'kv-${appName}-${take(suffix, 8)}'
  location: location
  properties: {
    tenantId: subscription().tenantId
    sku: {
      family: 'A'
      name: 'standard'
    }
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 7
  }
}

resource connectionStringSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: vault
  name: 'mysql-connection-string'
  properties: {
    value: 'server=${mysql.properties.fullyQualifiedDomainName};port=3306;database=${databaseName};user=${mysqlAdminLogin};password=${mysqlAdminPassword};SslMode=Required'
  }
}

resource assistantKeySecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: vault
  name: 'assistant-api-key'
  properties: {
    value: assistantApiKey
  }
}

resource plan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: 'plan-${appName}-${suffix}'
  location: location
  kind: 'linux'
  sku: {
    name: 'B1'
    tier: 'Basic'
  }
  properties: {
    reserved: true
  }
}

resource app 'Microsoft.Web/sites@2023-12-01' = {
  name: 'app-${appName}-${suffix}'
  location: location
  identity: { type: 'SystemAssigned' }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      alwaysOn: true
      healthCheckPath: '/health'
      minTlsVersion: '1.2'
      ftpsState: 'Disabled'
      appSettings: [
        { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: insights.properties.ConnectionString }
        { name: 'ConnectionStrings__StayDesk', value: '@Microsoft.KeyVault(SecretUri=${connectionStringSecret.properties.secretUri})' }
        { name: 'Assistant__ApiKey', value: '@Microsoft.KeyVault(SecretUri=${assistantKeySecret.properties.secretUri})' }
        { name: 'Assistant__Endpoint', value: assistantEndpoint }
        { name: 'Assistant__Model', value: assistantModel }
        // Migrations run from the pipeline (dotnet ef migrations bundle), never on app start in Azure.
        { name: 'Database__Migrate', value: 'false' }
        { name: 'Database__Seed', value: 'false' }
      ]
    }
  }
}

// The app reads its secrets from Key Vault with its managed identity; no secret lives in app settings.
resource appCanReadSecrets 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(vault.id, app.id, keyVaultSecretsUserRole)
  scope: vault
  properties: {
    principalId: app.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUserRole)
  }
}

output appUrl string = 'https://${app.properties.defaultHostName}'
output mysqlHost string = mysql.properties.fullyQualifiedDomainName
