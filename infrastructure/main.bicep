targetScope = 'resourceGroup'

@description('Name of the existing storage account.')
param storageAccountName string

@description('Region of the storage account.')
param storageLocation string

@description('Table names to manage on the storage account.')
param tables array = []

@description('Blob container names to manage on the storage account.')
param containers array = []

@description('Queue names to manage on the storage account.')
param queues array = []

@description('Name of the new Key Vault.')
param keyVaultName string

@description('Region of the Key Vault.')
param keyVaultLocation string

@description('Name of the existing Communication Services resource.')
param communicationServiceName string

@description('Name of the existing Email Services resource.')
param emailServiceName string

@description('Data location (lowercase) of the Communication Services resource.')
param communicationDataLocation string

@description('Data location of the Email Services resource.')
param emailDataLocation string

@description('Name of the Azure-managed email domain.')
param managedDomainName string = 'AzureManagedDomain'

@description('Name of the customer-managed email domain.')
param contactDomainName string

@description('Name of the Log Analytics workspace.')
param workspaceName string

@description('Name of the Application Insights component.')
param insightsName string

@description('Region of the observability resources.')
param observabilityLocation string

@description('Retention (days) of the Log Analytics workspace.')
param workspaceRetentionInDays int = 30

@description('Email address used for budget notifications (non-secret configuration).')
param budgetNotificationEmail string

@description('Region of the static web apps.')
param staticSitesLocation string

@description('Name of the Azure OpenAI account for the spam classifier.')
param openAiName string

@description('Region of the Azure OpenAI account.')
param openAiLocation string

@description('Name of the model deployment for the spam classifier.')
param openAiDeploymentName string = 'spam-classifier'

@description('Model to deploy for the spam classifier.')
param openAiModelName string = 'gpt-6-luna'

@description('Model version to deploy for the spam classifier.')
param openAiModelVersion string = '2026-09-22'

@description('Global Standard capacity (thousands of tokens per minute) of the spam classifier deployment.')
param openAiCapacity int = 20

@description('Name of the model deployment for the dashboard assistant.')
param openAiAssistantDeploymentName string = 'dashboard-assistant'

@description('Model to deploy for the dashboard assistant.')
param openAiAssistantModelName string = 'gpt-6-luna'

@description('Model version to deploy for the dashboard assistant.')
param openAiAssistantModelVersion string = '2026-09-22'

@description('Global Standard capacity (thousands of tokens per minute) of the dashboard assistant deployment.')
param openAiAssistantCapacity int = 10

@description('Name of the AI Services account that hosts the decision model.')
param decisionAccountName string

@description('Region of the decision model account.')
param decisionLocation string

@description('Name of the decision model deployment.')
param decisionDeploymentName string = 'entscheidung'

@description('Data Zone Standard capacity (thousands of tokens per minute) of the decision model deployment.')
param decisionCapacity int = 50

@description('Name of the Function App that runs the jobs app (queue triggers).')
param jobsAppName string

@description('Name of the Flex Consumption plan of the jobs app.')
param jobsPlanName string

@description('Region of the jobs app.')
param jobsLocation string

@description('Blob container the Flex Consumption plan deploys the jobs package from.')
param jobsDeploymentContainer string = 'jobs-deploy'

@description('Name of the public static web app.')
param websiteSiteName string

@description('Name of the internal dashboard static web app.')
param dashboardSiteName string

@description('Custom domains for the public site.')
param websiteCustomDomains array = []

@description('Custom domains for the dashboard.')
param dashboardCustomDomains array = []

module storage './modules/storage.bicep' = {
  name: 'storage'
  params: {
    storageAccountName: storageAccountName
    location: storageLocation
    tables: tables
    containers: containers
    queues: queues
  }
}

module keyvault './modules/keyvault.bicep' = {
  name: 'keyvault'
  params: {
    keyVaultName: keyVaultName
    location: keyVaultLocation
    tenantId: tenant().tenantId
  }
}

module communication './modules/communication.bicep' = {
  name: 'communication'
  params: {
    communicationServiceName: communicationServiceName
    emailServiceName: emailServiceName
    communicationDataLocation: communicationDataLocation
    emailDataLocation: emailDataLocation
    managedDomainName: managedDomainName
    contactDomainName: contactDomainName
  }
}

module observability './modules/observability.bicep' = {
  name: 'observability'
  params: {
    workspaceName: workspaceName
    insightsName: insightsName
    location: observabilityLocation
    workspaceRetentionInDays: workspaceRetentionInDays
    insightsRetentionInDays: 90
    budgetNotificationEmail: budgetNotificationEmail
  }
}

module staticSites './modules/static-sites.bicep' = {
  name: 'staticSites'
  params: {
    websiteSiteName: websiteSiteName
    dashboardSiteName: dashboardSiteName
    location: staticSitesLocation
    websiteCustomDomains: websiteCustomDomains
    dashboardCustomDomains: dashboardCustomDomains
  }
}

module openAi './modules/openai.bicep' = {
  name: 'openAi'
  params: {
    openAiName: openAiName
    location: openAiLocation
    // The spam classifier must stay first: the module loops in array order, so
    // reordering these entries would rename the already deployed deployments.
    deployments: [
      {
        name: openAiDeploymentName
        model: openAiModelName
        version: openAiModelVersion
        capacity: openAiCapacity
      }
      {
        name: openAiAssistantDeploymentName
        model: openAiAssistantModelName
        version: openAiAssistantModelVersion
        capacity: openAiAssistantCapacity
      }
    ]
  }
}

module decision './modules/decision.bicep' = {
  name: 'decision'
  params: {
    accountName: decisionAccountName
    location: decisionLocation
    deploymentName: decisionDeploymentName
    capacity: decisionCapacity
    keyVaultName: keyVaultName
  }
  dependsOn: [
    keyvault
  ]
}

module jobs './modules/function-app.bicep' = {
  name: 'jobs'
  params: {
    functionAppName: jobsAppName
    planName: jobsPlanName
    location: jobsLocation
    storageAccountName: storageAccountName
    deploymentContainerName: jobsDeploymentContainer
  }
  dependsOn: [
    storage
  ]
}
