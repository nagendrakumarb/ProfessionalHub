# Creator Deployment Providers

## Purpose

Creator supports selectable source-repository providers for publishing examination files. The provider contract keeps provider-specific REST API details out of the Creator dialog and allows another repository host to be added without changing exam validation.

## Current providers

| Capability | GitHub | Azure DevOps / Azure Repos |
| --- | --- | --- |
| Test repository access and branch | Yes | Yes |
| Validate an OEF exam before publishing | Yes | Yes |
| Publish exam file | Yes | Yes |
| Update the public exam index in the same commit | Yes | Yes |
| List, duplicate and remove published exams | Yes | Not yet |
| Publish website sign-in settings | Yes | Not yet |
| Publish signed advertising settings | Yes | Not yet |
| Provider catalogue and scheduled provider publication | GitHub-backed | Not yet |

Azure DevOps support in this release is intentionally limited to exam publishing. Creator displays this limitation in the deployment settings; it does not silently route GitHub-only operations to Azure DevOps.

## Azure DevOps setup

1. Create or select an Azure DevOps organization, project and Azure Repos Git repository.
2. Create a Personal Access Token scoped to **Code: Read & write**. Use the shortest practical expiry and do not share the token.
3. In Creator, open Website & sign-in settings and choose **Azure DevOps**.
4. Enter the organization name, project, repository, branch and repository folder. Enter the PAT in the access-token field.
5. Select **Test connection**. This is a read-only check of repository and branch access; it does not prove that the identity can push changes.
6. Save the settings, open an exam and use **Publish exam**.
7. Configure the website's existing hosting pipeline to build and deploy from the selected Azure Repos branch. A successful push alone does not deploy the website. The first publish is the write-permission check and may be rejected by branch policies.

The PAT is stored using the .NET Data Protection API in a per-user key ring under the current user's application-data folder. Existing legacy Windows DPAPI-protected values remain readable for backward compatibility. The token is not written to the repository or included in the public website. Protect the user's profile and key-ring directory as credential material; moving the settings file without its key ring will not make the token decryptable.

## Publishing behaviour

- The same OEF reader and publish validation used by the GitHub publisher runs before Azure DevOps publishing.
- The adapter reads the selected branch reference and checks whether the exam and index files already exist.
- It creates one Azure Repos push containing both the exam file and updated `index.json`, so the candidate-facing list and exam content move together in a single commit.
- If the branch has changed since it was read, Azure Repos can reject the stale ref update. Creator reports the error; retry after refreshing the target branch.
- Azure DevOps publishing requires a PAT with Code (Read & write) and an identity permitted to contribute to the target branch. Branch policies may require a pull request and can reject direct pushes.

## Implementation boundary

- `DeploymentSettings`, `ExamDeploymentRequest` and `DeploymentResult` form the provider-neutral contract. `IExamDeploymentProvider` exposes connection testing and exam publishing without requiring GitHub-specific settings, result types or file-path parameters at the call site.
- `GitHubPublisher` and `AzureDevOpsPublisher` implement that contract.
- `DeploymentProviderFactory` resolves the selected provider.
- `GitHubSettingsStore` retains its existing settings location, reads legacy Windows DPAPI tokens, and writes new tokens through the cross-platform Data Protection API.
- The shared website settings, signing, provider catalogue and schedule queue remain GitHub-backed until their workflows are separately adapted and verified.

## Security and deployment notes

Creator never logs the PAT. Treat the PAT as a password, revoke it if exposed, and rotate it before expiry. Use a dedicated least-privilege identity and avoid granting project or organization permissions beyond the required repository contribution.

The connection check is read-only: it verifies repository and branch visibility, not write authorization. The first actual push is the definitive write-permission check. The website deployment pipeline is a separate concern and must be configured by the repository owner.
