namespace ProfessionalHub.Services;

public enum DocumentPurposeDecision
{
    Accept,
    Review,
    Reject
}

public sealed record DocumentPurposeAssessment(
    DocumentPurposeDecision Decision,
    double Confidence,
    string DocumentType,
    string Message,
    IReadOnlyList<string> Evidence);

/// <summary>
/// Shared, content-based checks for deciding whether extracted file content belongs
/// in the selected feature. This is separate from file-format and OCR readability checks.
/// </summary>
public static class DocumentPurposeValidator
{
    private static readonly string[] MedicalTerms =
    [
        "patient", "hospital", "clinic", "doctor", "diagnosis", "prescription",
        "medicine", "pharmacy", "laboratory", "lab report", "blood test",
        "urine", "culture", "creatinine", "hba1c", "radiology", "discharge summary",
        "consultation", "medical", "dosage", "clinical", "test result", "laboratory test",
        "reference range", "prescribed", "patient name"
    ];

    private static readonly string[] RetailTerms =
    [
        "supermarket", "grocery", "dmart", "vegetables", "detergent",
        "household", "cashier", "billing counter", "shopping"
    ];

    private static readonly string[] FinanceTerms =
    [
        "invoice", "receipt", "bill no", "bill number", "grand total", "subtotal",
        "total amount", "amount paid", "balance due", "payment", "transaction",
        "transaction date", "payment date", "merchant", "debit", "credit", "balance", "gst", "tax invoice", "upi", "bank statement", "invoice number", "invoice reference", "line total"
    ];

    private static readonly string[] StockTerms =
    [
        "sku", "stock", "inventory", "product code", "item code",
        "quantity", "qty", "unit price", "purchase order", "opening balance"
    ];

    private static readonly string[] CareerTerms =
    [
        "resume", "curriculum vitae", "employment", "employer", "designation",
        "job title", "work experience", "responsibilities", "achievements",
        "skills", "education", "qualification", "university", "college",
        "certificate", "marksheet", "degree", "offer letter", "appointment",
        "salary slip", "relieving letter", "appraisal", "certification", "training"
    ];

    private static readonly string[] ContactTerms =
    [
        "phone", "mobile", "email", "e-mail", "contact", "address",
        "telephone", "website"
    ];

    public static DocumentPurposeAssessment Assess(string module, string? extractedText)
    {
        var text = (extractedText ?? string.Empty).Trim();
        if (text.Length < 12)
            return Review("Unclear document", 0.25, "There is not enough readable content to confirm what this document is. Review it before importing.", []);

        var normalized = Normalize(text);
        var medical = FindSignals(normalized, MedicalTerms);
        var retail = FindSignals(normalized, RetailTerms);
        var finance = FindSignals(normalized, FinanceTerms);
        var stock = FindSignals(normalized, StockTerms);
        var contacts = FindSignals(normalized, ContactTerms);
        var career = FindSignals(normalized, CareerTerms);
        var evidence = medical.Concat(retail).Concat(finance).Concat(stock).Concat(contacts).Concat(career).Distinct().Take(8).ToArray();

        var destination = Normalize(module);
        if (destination.Contains("prescription"))
        {
            if (medical.Count >= 2 && medical.Any(x => x is "prescription" or "medicine" or "dosage" or "mg"))
                return Accept("Prescription or medicine information", .91, "The content contains medicine or prescription details.", evidence);
            if (retail.Count >= 2 && medical.Count == 0)
                return Reject("Retail shopping receipt", .94, "This looks like a shopping receipt, not a prescription or medicine record.", evidence);
            return Review("Possible prescription information", .52, "The document type is not clear enough to confirm a medicine record. Check the medicine, dosage and patient details.", evidence);
        }

        if (destination.Contains("medical") || destination.Contains("health"))
        {
            if (medical.Count >= 2)
                return Accept("Medical or clinical document", .88, "The content contains medical, clinical or patient-related details.", evidence);
            if (retail.Count >= 2 && medical.Count == 0)
                return Reject("Retail shopping receipt", .95, "This looks like a general shopping receipt, not a medical record. Choose Household Expenses if you want to record it as a purchase.", evidence);
            if (finance.Count >= 3 && medical.Count == 0)
                return Reject("Financial document", .89, "This looks like a general bill or financial statement, not a medical record.", evidence);
            return Review("Unconfirmed medical document", .48, "The content does not yet clearly identify a medical record. Check the patient, healthcare provider and medical details before continuing.", evidence);
        }

        if (destination.Contains("income") || destination.Contains("finance") || destination.Contains("expense"))
        {
            if (finance.Count >= 2)
                return Accept(medical.Count >= 2 ? "Medical bill or payment record" : "Financial document", .86, "The content contains bill, receipt, payment or amount details suitable for household accounts.", evidence);
            if (medical.Count >= 2)
                return Reject("Clinical report without payment details", .87, "This looks like a medical report rather than a bill or payment record. A medical invoice with an amount and payment details can be recorded as a household expense.", evidence);
            return Review("Unconfirmed financial document", .50, "The content does not clearly show a bill, receipt, payment or financial transaction. Check it before adding it to household accounts.", evidence);
        }

        if (destination.Contains("stock"))
        {
            if (stock.Count >= 2)
                return Accept("Product or stock document", .85, "The content contains product, item or quantity details.", evidence);
            if (medical.Count >= 2 && stock.Count == 0)
                return Reject("Medical document", .88, "This looks like a medical record, not a household stock list or purchase record.", evidence);
            return Review("Unconfirmed stock document", .50, "The content does not clearly identify products or quantities. Check it before importing.", evidence);
        }

        if (destination.Contains("career") || destination.Contains("resume") || destination.Contains("employment"))
        {
            if (career.Count >= 2)
                return Accept("Career or education document", .88, "The content contains employment, education, skills or qualification details suitable for a career record.", evidence);
            if ((retail.Count >= 2 || finance.Count >= 3) && career.Count == 0)
                return Reject("Non-career document", .93, "This does not look like a career or education document. Choose a more suitable place for this file.", evidence);
            if (medical.Count >= 2 && career.Count == 0)
                return Reject("Medical document", .90, "This looks like a medical document, not a career or education record.", evidence);
            return Review("Unconfirmed career document", .50, "The content does not clearly identify a resume, employment, education or qualification document. Check it before saving.", evidence);
        }

        if (destination.Contains("directory"))
        {
            if (contacts.Count >= 2)
                return Accept("Contact information", .84, "The content contains contact details.", evidence);
            return Review("Unconfirmed contact document", .50, "The content does not clearly contain contact information. Check it before importing.", evidence);
        }

        // Vault, Quick Capture and other general-purpose destinations intentionally
        // allow varied content; purpose checks should not reject them by guesswork.
        return Accept("General-purpose content", .65, "This destination accepts different kinds of information. Review the content and continue when it looks right.", evidence);
    }

    private static DocumentPurposeAssessment Accept(string type, double confidence, string message, IReadOnlyList<string> evidence)
        => new(DocumentPurposeDecision.Accept, confidence, type, message, evidence);

    private static DocumentPurposeAssessment Review(string type, double confidence, string message, IReadOnlyList<string> evidence)
        => new(DocumentPurposeDecision.Review, confidence, type, message, evidence);

    private static DocumentPurposeAssessment Reject(string type, double confidence, string message, IReadOnlyList<string> evidence)
        => new(DocumentPurposeDecision.Reject, confidence, type, message, evidence);

    private static List<string> FindSignals(string text, IEnumerable<string> terms)
    {
        var padded = $" {text} ";
        // A duplicated phrase or a short phrase contained in a longer phrase must
        // not inflate the evidence count. For example, one "invoice number" is one
        // financial signal, not separate "invoice" and "invoice number" signals.
        var matched = terms
            .Select(Normalize)
            .Where(term => term.Length > 0 &&
                (padded.Contains($" {term} ", StringComparison.Ordinal)
                 || padded.Contains($" {term.Replace(" ", string.Empty)} ", StringComparison.Ordinal)))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return matched
            .Where(term => !matched.Any(other =>
                other.Length > term.Length &&
                other.Replace(" ", string.Empty).Contains(term.Replace(" ", string.Empty), StringComparison.Ordinal)))
            .ToList();
    }

    private static string Normalize(string value)
    {
        var chars = value.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : ' ').ToArray();
        return string.Join(' ', new string(chars).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
