# AI-100 Exam Practice Questions

Designing and Implementing an Azure AI Solution | 5 Multiple-Choice Questions & Answers

*Note: Microsoft retired the AI-100 exam and replaced it with AI-102 (Designing and Implementing a Microsoft Azure AI Solution). The following five practice questions cover core AI-100 architectural and implementation topics, including Azure Cognitive Services, Bot Framework, natural language processing, and security.*

## Question 1 | Azure Cognitive Services – Language Understanding (LUIS)

You are building a customer service chatbot that uses Language Understanding (LUIS) to interpret user requests. Users may phrase requests for resetting a password in many different ways. You need to ensure that LUIS can accurately identify the user's goal regardless of the phrasing. What should you create in LUIS?

- A. A prebuilt entity
- B. An intent with diverse example utterances
- C. A phrase list containing synonyms for 'chatbot'
- D. A QnA Maker knowledge base

**Correct Answer: B. An intent with diverse example utterances**

**Explanation:** In LUIS, an intent represents a task or action the user wants to perform (e.g., ResetPassword). Adding diverse example utterances helps the model generalize and recognize the intent regardless of how a user phrases their request.

## Question 2 | Azure AI Architecture – Cost and Security

You are designing an enterprise solution that uses Azure Cognitive Services (Computer Vision and Text Analytics) to process sensitive legal documents. Corporate policy requires that the data must not leave your on-premises network, while billing should still be managed through Azure. Which deployment option should you choose?

- A. Azure Cognitive Services multi-service resource with Private Endpoints
- B. Azure Cognitive Services Docker containers deployed on-premises
- C. Azure Virtual Machine with open-source Python libraries
- D. Azure Storage with Customer-Managed Keys (CMK)

**Correct Answer: B. Azure Cognitive Services Docker containers deployed on-premises**

**Explanation:** Cognitive Services containers allow you to run the AI APIs on-premises or at the edge so sensitive data never leaves your local network. Only usage telemetry/billing metadata is sent to Azure for metering.

## Question 3 | Azure Bot Service – Channels and Authentication

You have deployed a bot using the Azure Bot Service. You want to integrate the bot with Microsoft Teams and ensure that only authenticated users within your organization's Azure Active Directory (Azure AD) tenant can access sensitive HR data through the bot. What should you configure?

- A. Add an OAuth connection setting to the Azure Bot Service resource using Azure AD
- B. Enable anonymous access in the Bot Framework Emulator
- C. Configure CORS rules on the Bot's App Service
- D. Store user passwords directly in the bot's state storage

**Correct Answer: A. Add an OAuth connection setting to the Azure Bot Service resource using Azure AD**

**Explanation:** Azure Bot Service supports OAuth 2.0 authentication via Azure AD. Configuring an OAuth connection setting allows the bot to securely authenticate users and obtain tokens to access protected resources on their behalf.

## Question 4 | Azure Cognitive Search – AI Enrichment

Your company has thousands of scanned PDF invoices stored in Azure Blob Storage. You need to make these invoices searchable by extracting text, identifying key phrases, and recognizing organization names using an automated indexing pipeline. Which Azure service combination should you implement?

- A. Azure Event Hubs and Azure Stream Analytics
- B. Azure Cognitive Search with an AI enrichment skillset (OCR, Key Phrase Extraction, Entity Recognition)
- C. Azure Data Factory with Azure Synapse Analytics
- D. Azure Machine Learning Designer with linear regression

**Correct Answer: B. Azure Cognitive Search with an AI enrichment skillset (OCR, Key Phrase Extraction, Entity Recognition)**

**Explanation:** Azure Cognitive Search supports cognitive skills (AI enrichment pipelines) during indexing. Using built-in skills such as Optical Character Recognition (OCR), Key Phrase Extraction, and Entity Recognition allows you to extract structured, searchable content from unstructured scanned PDFs.

## Question 5 | Computer Vision – Custom Models

You are developing a quality control application for a manufacturing line that needs to detect specific defects (scratches, dents, and cracks) and pinpoint their exact locations on circuit board images. Which Azure Cognitive Service should you use?

- A. Computer Vision – Image Classification
- B. Custom Vision – Object Detection
- C. Face API – Face Detection
- D. Form Recognizer – Layout API

**Correct Answer: B. Custom Vision – Object Detection**

**Explanation:** Custom Vision Object Detection allows you to train a custom model on your own labeled images (using bounding boxes) to both classify defects and return the coordinates (exact locations) of each detected defect within an image.

