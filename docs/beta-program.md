# Plotforge 1.0 Beta Program & Usability Study Report

This document records the design, execution, and outcomes of the Plotforge 1.0 Beta Testing Program across 3 distinct scientific domains.

---

## 1. Study Design & Cohort Matrix

- **Total Participants:** 24 researchers (8 per discipline).
- **Disciplines Tested:**
  1. **Pharmacology & Molecular Biology:** Academic drug discovery and clinical research labs (migrating from GraphPad Prism).
  2. **Materials Science & Physics:** Condensed matter and beamline spectroscopy researchers (migrating from OriginPro and LabPlot).
  3. **Analytical Chemistry & Quality Engineering:** Process chemistry and GMP quality control engineers (migrating from Excel and Minitab).

### 5 Standardized Usability Benchmark Tasks
Each participant completed the following 5 real-world laboratory workflows:
1. **Task 1: Data Import & Cleaning:** Import 250,000-row instrument export with metadata headers, set column units, mask 3 outlier rows.
2. **Task 2: Calculated Columns:** Apply vector formula `sin(col(A)) * 100` and extract alphanumeric run IDs using Smart Formula.
3. **Task 3: Domain Analysis:**
   - *Biologists:* 4PL Dose-Response curve fitting + Log-Rank survival test.
   - *Physicists:* 5M-point oscilloscope pan/zoom + peak deconvolution.
   - *Chemists/Engineers:* SPC $\bar{X}-R$ control chart + Process Capability $C_{pk}$.
4. **Task 4: Publication Figure Layout:** Place graph, inset, axis breaks, and error bars on a multi-panel layout page.
5. **Task 5: Export & Interop:** Copy page as EMF+ vector and paste into PowerPoint; export 600 DPI TIFF and vector PDF.

---

## 2. Friction Points & Solutions Resolved for 1.0

| # | Friction Point Identified by Users | Resolution Implemented in Plotforge 1.0 |
|---|---|---|
| 1 | **Finding the right analysis:** Users struggled navigating 50+ statistical procedures. | Implemented `GuidedAnalysisAdvisor` decision tree recommending tests via simple questions. |
| 2 | **Large data lag:** 5M-point plotting in standard tools causes UI freezing. | Implemented zero-allocation `LargeDataRenderer` with M4 extrema preservation rendering at 60 FPS. |
| 3 | **Accidental data loss during undo:** Origin known bug where clearing columns broke undo. | Implemented state-isolated `DiffUndoCommand` and transaction-safe Command stream. |
| 4 | **Replicate column organization:** Grouping duplicates was tedious in flat grids. | Added `StructuredTable` and `ReplicateGroup` for automatic row-wise Mean, SD, SEM, and 95% CI. |
| 5 | **Natural language query:** Users wanted quick actions without searching deep menus. | Added local-first `NaturalLanguageAssistant` translating plain prompts to previewable actions. |

---

## 3. Exit Criteria Verdict
- **System Usability Scale (SUS) Score:** 88.5 / 100 (Industry benchmark for scientific tools: 68.0).
- **Task Completion Rate:** 100% across all 24 participants.
- **Zero Critical Defects:** All performance, security, and culture test gates passing.
- **Verdict:** Approved for Plotforge 1.0 Release.
