# Exam Question Bank, Blueprint and Delivery Plan

## Purpose

Build OpenExam into a commercial exam-conducting platform—not merely a practice simulator—using a reusable per-exam question bank, controlled question/mark allocation and a complete provider-to-candidate workflow. Adopt relevant Microsoft certification assessment principles while preserving Avalonia Creator, protobuf OEF as the single source of truth, Blazor WebAssembly, existing provider rules and static GitHub Pages deployment. No Web API or database is to be introduced.

This document records the current implementation audit and the agreed implementation sequence. It does not claim that the new question-bank features are implemented.

## Current implementation audit

### Exam content and authoring

- An exam is currently represented by one `.oef` file.
- `Exam` contains `Properties` and a list of `Sections`.
- Each `Section` contains a title and its questions.
- Each `Question` currently contains question text, image, answer(s), options and explanation. The current question model primarily supports single-choice and multiple-choice questions.
- Creator already supports adding, renaming, reordering and removing sections, and adding, editing, moving and deleting questions.
- Therefore, sections are not wholly missing. What is missing is a proper section blueprint and section-level exam configuration: objectives, weight, question allocation, marks, selection rules and delivery rules.
- Questions are embedded in the exam file. The question-bank foundation now provides stable question identities, pool membership, tags and version tracking. Creator still needs a consolidated bank-management experience.

### Current delivery behaviour

- The WebApp has separate Practice and Exam modes.
- Practice currently offers all questions, selected sections, or a random count, plus optional question/option shuffling and an optional timer.
- Real Exam mode currently forces the question set to all questions and shuffles the order. It does not use a Creator-configured real-exam question count or section allocation.
- Practice and real exam currently read from the same question set. There is no enforced practice-only pool and real-exam-only pool.
- The WebApp stores attempt summaries, but the stored attempt record does not contain the stable IDs of questions presented. Consequently, it cannot reliably exclude previously seen questions on later attempts.
- The desktop Simulator also stores attempt summaries by exam file path; it does not maintain a question-exposure ledger.
- Existing random selection is a fresh random draw, not a no-repeat allocation system. A new random seed does not guarantee that a candidate will not see a question again.
- Existing section result breakdown is present, but it is based on the questions selected for that attempt rather than a configurable exam blueprint.

## Microsoft certification methodology to adopt

Microsoft's published exam guidance describes an objective domain (the skills measured) and a blueprinting process that determines how many questions assess each skill area. More critical or frequently performed skills receive greater representation. Case studies use work-like scenarios to assess analysis and decision-making. Microsoft's exam experience can include multiple-choice, drag-and-drop, build-list, hot-area, case-study and lab experiences, along with navigation, flag-for-review and review screens.

The design should adopt these principles without copying Microsoft exam content or implying that every Microsoft exam uses the same layout:

1. **Skills/objective domain first** — define what the exam measures before deciding the question count.
2. **Section blueprint** — configure section/domain weight or exact question count, and validate the total.
3. **Controlled question sampling** — select a configured number of questions from the eligible bank, not automatically every question in the bank.
4. **Separate preparation and assessment content** — practice questions are not eligible for real exams; real-exam questions are not served in practice mode.
5. **Question variety** — retain current single/multiple choice and design an extensible question-type model for future build-list, drag/drop, hot-area, case-study and practical-task experiences.
6. **Attempt integrity** — record the question identities presented, exam/bank version, mode and section allocation.
7. **Review and scoring** — support marks/weights, section-level results, unanswered/flagged review and configurable section navigation rules.
8. **Versioned content** — published exam attempts must remain attributable to the exact exam and question-bank version used.

Official references:
- [Microsoft exam duration and exam experience](https://learn.microsoft.com/en-us/credentials/support/exam-duration-exam-experience/)
- [Microsoft certification exam FAQ — objective domain and blueprinting](https://learn.microsoft.com/en-in/credentials/certifications/frequently-asked-questions)
- [Microsoft preparation and practice assessments](https://learn.microsoft.com/en-in/credentials/certifications/prepare-exam)

## Target logical model

### Exam identity and version

Each published exam has its own stable `ExamId`. Its question bank, section blueprint, delivery rules and attempt history are scoped to that exam. A new published exam version references an immutable bank version so that old results can still be interpreted correctly.

### Question bank

A bank belongs to one `ExamId` and has a version. Each question needs a stable `QuestionId` independent of its display number or position.

Question metadata should support:
- Section/domain and objective/skill tags.
- Pool classification: Practice, RealExam, or an explicitly permitted shared classification. Default policy is strict separation; the same question must not silently enter both pools.
- Difficulty and question type.
- Marks and optional negative marks.
- Active/retired status and content version.
- Scenario/case-study grouping where relevant.

All OEF content must remain readable across supported file generations. Optional fields may be absent, empty or populated; readers must handle each case safely. Missing question identities are assigned deterministically and persisted only when the owner explicitly saves. Tests must prove repeated reads do not change identities and that reading never rewrites the source.

### Section blueprint

Each section should have a stable ID, display title, objective/skills measured, description/instructions, ordering, and its own delivery allocation.

For each mode, Creator should be able to configure either:
- An exact question count from that section's eligible pool; or
- A percentage/weight that is converted into an exact count using a documented rounding rule.

The blueprint must validate that:
- Requested counts do not exceed eligible active questions.
- Every required section can meet its allocation.
- The sum of section allocations equals the configured exam question count.
- Marks and time rules are internally consistent.

### Practice and real-exam separation

- Practice mode draws only from the Practice pool.
- Real Exam mode draws only from the RealExam pool.
- Creator validates that the pools do not overlap unless a future explicit policy allows it.
- Practice may offer a full-bank learning mode, selected sections, or a configurable number of questions.
- Practice no-repeat applies per candidate, exam ID, exam version and practice pool. Once the eligible unseen pool is exhausted, the product must show that fact and follow an explicit configured policy; it must not silently repeat questions while claiming no-repeat.
- Real exams use the Creator blueprint and never use the Practice pool.
- Real-exam question exposure is recorded separately from practice exposure.

### Attempt exposure ledger

An attempt record must include candidate scope, exam ID/version, bank version, mode, attempt ID, status, start/completion time, selected question IDs, section allocations, and results.

Question exposure should be recorded at attempt creation/start, not only after successful submission, so refreshing or abandoning an attempt cannot trivially cause the same questions to be served again. The product must distinguish completed, abandoned and interrupted attempts.

The existing browser data store can persist candidate-scoped history. Cross-device no-repeat depends on the candidate using the same synchronized data source. Because the WebApp is static Blazor WASM on GitHub Pages, browser code and downloaded question data are visible to the candidate. This design can provide practical candidate-scoped question rotation, but it cannot provide server-enforced secrecy, global cross-device locking, or high-stakes anti-tampering guarantees. Those guarantees require a trusted server-side question-selection and grading boundary. Do not describe a static client-only solution as a secure proctored exam system.

## Reorganised implementation batches

The complete work is organised into **three batches**, as agreed. The batches cover the full provider-to-candidate workflow; no requested feature is split into an untracked extra batch.

### Batch 1 — Provider Management & Publishing
**Status: Partially complete; core provider/profile and publishing foundation exists. Scheduled execution and end-to-end dependency verification remain.**

Applications: **Creator**, shared provider/publishing services and the GitHub Publisher repository/workflow. Candidate-facing catalogue integration is completed in Batch 3.

- Create and maintain provider profiles, identity, contact/public details and lifecycle status.
- Configure weekly availability, working days, time windows and capacity.
- Associate exams with providers and enforce provider ownership/assignment rules.
- Configure provider-level exam rules and eligibility prerequisites.
- Support exam/provider draft, publish, unpublish and removal states.
- Publish provider profiles and exam catalogue data through the existing GitHub publishing flow.
- Support scheduled publish and unpublish with an actual execution mechanism, not just a date/time field. The scheduled workflow must run from the public Publisher repository with narrowly scoped credentials/secrets; do not introduce a Web API or database.
- Validate dependencies before publishing: provider exists and is active, exam association is valid, required exam content/rules are ready, and catalogue references are consistent.
- Verify update, unpublish and removal synchronization so stale provider/exam entries are not left in the public catalogue.
- Provide customer-friendly Creator screens with guided explanations, examples, validation and understandable schedule/publish statuses.
- Add tests for provider lifecycle, availability, assignment, scheduling, dependency checks and publish/unpublish synchronization.

### Batch 2 — Examination Management, OEF & Question Bank
**Status: In progress. The current work is here.**

Applications: **Creator**, shared **OpenExam Core/ExamIO/Creator.Engine** libraries and the **Simulator** where shared authoring/reading behaviour applies.

- Keep the existing protobuf-based **OEF as the single canonical exam file and source of truth**. The question bank is reusable content owned by the exam and remains inside OEF. No separate bank file, alternate format, database or parallel methodology.
- Design for conducting and administering scheduled, paid/commercial-style assessments; practice is a preparation mode, not the product's sole purpose.
- Make OEF readers/writers consistently handle optional properties when absent, empty or populated. Preserve supplied values; apply safe defaults only where needed. Reading must not rewrite the source file.
- Keep stable ExamId, QuestionBankId/version, SectionId and QuestionId identities. Missing identities must be deterministic across repeated reads and saved only when the owner explicitly saves.
- Maintain the per-exam question bank inside the OEF sections. Support Practice, Real Exam and Unassigned classification, active/retired state, difficulty, question type, objective/tags, marks and negative marks.
- Provide a consolidated Creator question-bank workflow: create/edit, classify, assign to section/objective, reorder/move, activate/retire, search/filter and review bank summaries. Avoid a duplicate editor or scattered near-identical screens.
- Define section/domain objectives and a Microsoft-certification-style blueprint: section weights or exact question counts, total exam count, allocation/rounding rules, duration, pass mark, scoring and navigation/review rules.
- Configure Practice and Real Exam pools and selection rules independently. Practice must not draw Real Exam-only questions; Real Exam must not draw Practice-only questions.
- Configure practice learning modes and real-exam allocation, including section-wise question selection and bank-capacity validation.
- Support exam policy settings already requested: required practice attempts/pass rate, failure cooldown, passed-retake policy, maximum failed retakes, reschedule limits, advance scheduling, cancellation cutoff and no-show grace period.
- Validate the complete exam and blueprint before publishing: required pools, active eligible questions, content/options/correct answers, identity uniqueness, section allocations, scoring and policy consistency.
- Preserve existing OEF files and question content; support absent/empty/populated optional fields without describing any supported file content as obsolete.
- Add unit/round-trip/compatibility tests for OEF read/write paths, question-bank metadata, pool separation, blueprint calculations and publish readiness.

### Batch 3 — Candidate WebApp, Simulator Delivery, Scheduling & Final Verification
**Status: Not started as a complete end-to-end batch; existing partial functionality must be integrated and verified.**

Applications: **Candidate WebApp**, **Simulator**, **Creator publishing integration** and shared OpenExam libraries.

- Make the Candidate WebApp the primary candidate-facing exam-conducting experience. Show the published provider catalogue and eligible exams, provider details, availability and current publish status.
- Keep the desktop Simulator compatible with the shared OEF selection, scoring and attempt rules for local testing/validation; it must not become a separate exam format or a substitute for the Candidate WebApp.
- Allow candidates to select an eligible provider/exam and schedule within provider availability, capacity and advance-booking rules.
- Enforce candidate access and exam prerequisites, including required practice attempts/pass rate, cooldown, passed-retake policy, reschedule limits, cancellation cutoff and no-show grace period.
- Deliver Practice and Real Exam using the OEF question bank and Batch 2 blueprint. Never select from the wrong pool.
- Implement no-repeat practice selection per candidate/exam/version using stable QuestionIds. Record exposure so refreshes, abandoned and interrupted attempts do not cause previously seen questions to be served again before the eligible pool is exhausted. Define and display the pool-exhaustion behaviour.
- Record attempt identity, candidate scope, exam/bank version, mode, selected question IDs, section allocations, status and timestamps at attempt start.
- Provide candidate exam experience: instructions, timed delivery, section navigation, progress, flag/review, unanswered review, submission and result breakdown.
- Apply configured marks, negative marks, pass mark and section-level scoring consistently in WebApp and Simulator.
- Keep practice and real-exam histories/exposure separate. Preserve attempt results against the exact published exam and bank version.
- Synchronize publish, update, unpublish and removal changes from the GitHub catalogue; handle stale/offline catalogue data clearly.
- Issue a **premium, professional digital certificate immediately after a candidate successfully completes a Real Exam** (never for Practice or a failed/incomplete attempt). Create an original design informed by the visual quality of professional Canva course/completion certificates, without copying a Canva template. Use a polished A4 landscape layout suitable for screen display, PDF download and printing; include issuer/provider branding, candidate name, exam/credential title, achievement statement, issue date, unique certificate/credential ID, authorised issuer/signatory details and a QR code or verification link. Show only approved result details (for example score/grade when the provider enables them). Provide a public certificate verification experience backed by the published static catalogue/credential data, and clearly respect the GitHub Pages client-only trust boundary—do not claim tamper-proof or independently accredited status without a trusted issuer/signing service. Store certificate issuance against the successful Real Exam attempt and published exam version; prevent duplicate issuance on refresh/re-entry; support viewing and downloading/reprinting the same issued certificate. Add tests for pass/fail/incomplete eligibility, issuance idempotency, identity/version binding, QR/verification data and PDF output.
- Verify certificates and existing candidate profile/provider flows remain intact.
- Run full Creator, shared-library, Simulator, WebApp and test-project verification; verify the complete provider → published catalogue → candidate scheduling → practice → real exam → results journey.
- Document the client-only GitHub Pages security boundary. Do not claim server-enforced secrecy, global cross-device locking or high-stakes anti-tampering without a trusted server; do not add a Web API or database.

### Execution rules

- Work in order: finish outstanding Batch 1 items, then complete Batch 2, then Batch 3.
- Batch 1 provider scheduling foundation and some provider/publishing work already exist; do not rebuild completed functionality.
- The current active implementation task is **Batch 2 OEF/question-bank compatibility and Creator publish validation**. The recent changes are not a reason to relabel this as Batch 1.
- Cleanup/slimming/refactoring is a separate follow-on after all three batches are complete and verified.
- All work stays on `completion/professionalhub-final`. Do not modify `main` unless explicitly instructed.

## Acceptance criteria

The work is complete only when automated tests demonstrate all of the following:

1. A published exam has an independent, versioned question bank and blueprint.
2. A real exam selects exactly the configured total and section allocations (or fails validation if the bank cannot satisfy them).
3. A real exam never selects a Practice-only question.
4. Practice never selects a RealExam-only question.
5. A candidate does not receive a previously exposed Practice QuestionId again until the eligible unseen pool is exhausted.
6. An abandoned attempt still records the questions already exposed.
7. Results preserve the correct section, marks and exam/bank version.
8. Existing OEF files still open without data loss, and no existing exam is silently deleted or rewritten.
9. Existing provider requirements, scheduling and certificate behaviour remain intact.
10. All Creator/WebApp/test CI checks pass on `completion/professionalhub-final`; `main` is not modified as part of this work.
