# Exam Question Bank, Blueprint and Delivery Plan

## Purpose

Bring OpenExam's exam authoring and delivery closer to the structure and assessment methodology used by Microsoft certification exams, while preserving the existing Creator, WebApp, OEF files, provider rules, and static GitHub Pages deployment.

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

The earlier provider/publishing work remains part of the exam platform. The question-bank work is now made explicit and sequenced before delivery changes that depend on it.

### Batch 1 — Exam content identity and question-bank foundation
**Status: Partially implemented; automated foundation coverage has now been added.**

- The shared OEF model already carries stable ExamId, QuestionBankId, QuestionBankVersion, SectionId and QuestionId values.
- Questions are stored once inside their OEF sections and classified with Pool, Difficulty, QuestionType, Objective, Tags, Marks and IsActive fields. No separate question-bank file or database has been introduced.
- Creator.Engine already has a QuestionBankService for pool filtering, bank summaries, metadata validation and publish-readiness validation. Publishing now reads the selected OEF file and blocks upload when required pools, question content, answers or bank metadata are invalid.
- New Creator questions are initially assigned to Practice; questions are still physically stored once in the OEF section collection.
- Automated tests cover pool filtering, section association, bank summary counts, invalid metadata, OEF round-trip persistence, absent optional-field defaults, question moves/reordering, section/question duplication, and question-bank versioning.
- OEF files using the NRBF serialization representation receive deterministic exam, bank, section and question IDs derived from their content/position when those fields are absent. Reading does not rewrite the source file; IDs persist when the owner explicitly saves.
- QuestionBankVersion now advances once when a changed bank is saved, does not advance for repeated no-change saves or exam-property-only edits, and remains monotonic when saved bank changes are undone and saved again.
- Regression tests cover repeated reads, OEF round trips, pool selection, validation, duplicate-question identity/metadata, and bank-version save/undo behaviour. Complete the same absent/empty/populated optional-field review across supported OEF serialization representations.
- Remaining work: finish OEF optional-field compatibility tests and complete the Creator question-bank management UX. Publish-time validation is now enforced before upload.
- Do not treat this batch as complete until OEF compatibility and Creator authoring flows are verified.

- Ensure stable ExamId, SectionId and QuestionId handling across supported OEF files, including files where optional identity fields are absent.
- Define a per-exam, versioned question bank and metadata contract.
- Separate Practice and RealExam pools.
- Add Creator bank management: add/edit/retire questions, assign section/objective, pool, difficulty, type and marks.
- Keep existing question authoring usable; avoid a parallel duplicate editor.
- Add validation and compatibility tests for OEF files with absent, empty and populated optional fields.

### Batch 2 — Exam blueprint and Creator configuration
**Status: Partially present; new blueprint work not started.**

- Upgrade sections from title-only containers to configurable exam domains/sections.
- Add skills/objectives, section weights or exact question counts, marks, and optional section rules.
- Configure total real-exam question count, section allocation, duration, pass mark, scoring and randomization.
- Configure practice question count and learning modes independently.
- Validate bank capacity, pool separation, section allocations and scoring before publish.
- Preview a generated real exam and practice set in Creator before publishing.

### Batch 3 — Candidate selection, no-repeat and attempt integrity
**Status: Partially present; exposure tracking not started.**

- Implement deterministic, testable blueprint-based selection.
- Exclude previously exposed practice QuestionIds for the same candidate/exam/version.
- Keep practice and real exposure ledgers separate.
- Define behaviour when the unseen pool is exhausted.
- Record selected IDs and bank/exam versions at attempt start, including abandoned/interrupted attempts.
- Preserve section identity through shuffle, scoring and result review.

### Batch 4 — WebApp exam delivery and results
**Status: Partially present; blueprint-driven delivery not started.**

- Replace the current real-mode “all questions” behaviour with the published real-exam blueprint.
- Replace the current practice selection against the whole OEF with the Practice pool and no-repeat policy.
- Deliver section-wise instructions, progress, review/lock rules and section results.
- Support marks-based scoring and future question types through an extensible renderer/scorer.
- Keep scheduling, provider validation, certificates and current candidate profile flow working.
- Add end-to-end tests proving no practice question can enter a real exam and no previously exposed practice question is repeated before pool exhaustion.

### Batch 5 — Publishing, compatibility and final verification
**Status: Partially present; new bank publishing not started.**

- Publish versioned exam metadata, question-bank assets and blueprint through the existing Publisher workflow.
- Ensure the public catalogue contains only explicitly published content.
- Preserve old published OEF exams and their existing results.
- Verify update/unpublish behaviour, stale bank handling, offline behaviour and browser storage.
- Run Creator, WebApp and test suites; verify the full candidate journey.
- Document the client-only security boundary and do not claim server-grade exam security.

### Separate existing provider/publishing work

Provider profiles, weekly availability, catalogue publishing, provider assignment and provider-gated candidate access already exist in part. Scheduled provider publish/unpublish and true provider dependency checks remain incomplete. These are tracked separately from the question-bank batches so that they do not block the question-bank data model.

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
