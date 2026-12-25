using './main.bicep'

param storageAccountName = 'alpakasoelde'
param storageLocation = 'germanywestcentral'
param tables = [
  'alpakas'
  'gutscheine'
  'messages'
  'produkte'
  'abrechnung'
  'websiteentwuerfe'
  'pushabos'
  'personen'
  'pageviews'
]
param containers = [
  'alpakas'
  'event-documents'
  'website-entwuerfe'
  'jobs-deploy'
]
param queues = [
  'new-message'
  'new-message-poison'
  'test-push'
]

param keyVaultName = 'kv-alpakasoelde'
param keyVaultLocation = 'germanywestcentral'

param communicationServiceName = 'acs-alpakasoelde'
param emailServiceName = 'alpakasoelde'
param communicationDataLocation = 'germany'
param emailDataLocation = 'Germany'
param managedDomainName = 'AzureManagedDomain'
param contactDomainName = 'kontakt.alpakasoelde.at'

param workspaceName = 'Alpakasoelde-LogAnalyticsWorkspace'
param insightsName = 'alpakasoelde-insights'
param observabilityLocation = 'germanywestcentral'
param workspaceRetentionInDays = 30
param budgetNotificationEmail = 'j.wegenschimmel@gmail.com'

param staticSitesLocation = 'westeurope'
param websiteSiteName = 'alpakasoelde'
param dashboardSiteName = 'alpakasoelde-dashboard'
param websiteCustomDomains = [
  'alpakasoelde.at'
  'www.alpakasoelde.at'
]
param dashboardCustomDomains = [
  'dashboard.alpakasoelde.at'
]

param openAiName = 'openai-alpakasoelde'
param openAiLocation = 'germanywestcentral'
param openAiDeploymentName = 'spam-classifier'
param openAiModelName = 'gpt-6-luna'
param openAiModelVersion = '2026-09-22'
param openAiCapacity = 20
param openAiAssistantDeploymentName = 'dashboard-assistant'
param openAiAssistantModelName = 'gpt-6-luna'
param openAiAssistantModelVersion = '2026-09-22'
param openAiAssistantCapacity = 10

param decisionAccountName = 'alpakasoelde-ai'
param decisionLocation = 'germanywestcentral'
param decisionDeploymentName = 'entscheidung'
param decisionCapacity = 50

// Queue triggers need a real Function App: Static Web Apps only run HTTP functions.
param jobsAppName = 'func-alpakasoelde-jobs'
param jobsPlanName = 'plan-alpakasoelde-jobs'
param jobsLocation = 'germanywestcentral'
