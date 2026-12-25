@description('Name of the AI Services account that hosts the decision model; also its subdomain.')
param accountName string

@description('Region of the AI Services account.')
param location string

@description('Name of the decision model deployment.')
param deploymentName string

@description('Data Zone Standard capacity (thousands of tokens per minute).')
param capacity int

@description('Key Vault that receives the endpoint, key and deployment name for the app settings sync.')
param keyVaultName string

// A second account next to the OpenAI one: Microsoft-format models need kind AIServices.
resource account 'Microsoft.CognitiveServices/accounts@2024-10-01' = {
  name: accountName
  location: location
  kind: 'AIServices'
  sku: {
    name: 'S0'
  }
  properties: {
    customSubDomainName: accountName
    publicNetworkAccess: 'Enabled'
  }
}

// Data Zone Standard keeps the processing of contact messages inside the EU.
resource deployment 'Microsoft.CognitiveServices/accounts/deployments@2024-10-01' = {
  parent: account
  name: deploymentName
  properties: {
    model: {
      format: 'Microsoft'
      name: 'Microsoft-Decision-1.1'
      version: '1'
    }
  }
  sku: {
    name: 'DataZoneStandard'
    capacity: capacity
  }
}

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' existing = {
  name: keyVaultName
}

resource endpointSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'DecisionEndpoint'
  properties: {
    value: 'https://${account.properties.customSubDomainName}.cognitiveservices.azure.com'
  }
}

resource apiKeySecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'DecisionApiKey'
  properties: {
    value: account.listKeys().key1
  }
}

resource deploymentSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'DecisionDeployment'
  properties: {
    value: deployment.name
  }
}
