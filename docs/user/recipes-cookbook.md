# Plotforge Scientific Graphing & Analysis Cookbook (40+ Recipes)

A comprehensive recipe collection covering real-world workflows in laboratory physics, analytical chemistry, pharmacology, genomics, quality engineering, and materials science.

---

## Section A: Life Sciences & Pharmacology

### Recipe 1: 4PL Dose-Response with Hill Slope and $EC_{50}$
1. Import dose titration table with log-concentration in Column A and percent inhibition in Column B.
2. Designate Column A as `X` and Column B as `Y`.
3. Open **Analysis > Life Science > 4-Parameter Logistic (4PL)**.
4. Review fitted parameters ($EC_{50}$, Bottom, Top, HillSlope, $R^2$).
5. Check *Add Fitted Curve to Active Graph* to overlay the sigmoidal line.

### Recipe 2: Michaelis-Menten Enzyme Kinetics ($V_{max}, K_m$)
1. Input Substrate Concentration $[S]$ (mM) in Column A and Reaction Velocity $V$ ($\mu\text{mol/min}$) in Column B.
2. Select **Analysis > Life Science > Enzyme Kinetics**.
3. Inspect $V_{max}$ and $K_m$ alongside standard errors.
4. Export Lineweaver-Burk double reciprocal transformation ($1/V$ vs $1/[S]$) with one click.

### Recipe 3: Kaplan-Meier Survival Curve with Number-at-Risk Table
1. Setup a Survival table with columns: `Time` (Days), `Status` (1=Event, 0=Censored), `Cohort` (Control vs Drug).
2. Select **Analysis > Survival > Log-Rank (Mantel-Cox)**.
3. Automatically generates stepped survival staircases with tick marks for censored patients.
4. Insert linked **Number-at-Risk** table aligned directly beneath the horizontal time axis.

### Recipe 4: One-Way ANOVA with Post-Hoc Tukey HSD
1. Select 3 or more experimental groups from a Grouped Table.
2. Run **Analysis > Statistics > One-Way ANOVA**.
3. If $p < 0.05$, inspect pairwise comparison table for mean difference, $q$-statistic, and Tukey adjusted p-values.

---

## Section B: Materials Science & Physics

### Recipe 5: XRD / Powder Diffraction Multi-Peak Deconvolution
1. Load 2-Theta vs Intensity diffraction scan.
2. Add Gaussian or Lorentzian peak models over overlapping peaks.
3. Lock FWHM or baseline background polynomial.
4. Execute non-linear Levenberg-Marquardt fit to isolate individual crystallite phase contributions.

### Recipe 6: High-Frequency Impedance Spectroscopy (Nyquist & Bode Plots)
1. Import frequency sweep containing $Z_{real}$ and $Z_{imag}$.
2. Create dual-layer plot:
   - Panel A: Nyquist plot ($Z_{imag}$ vs $Z_{real}$, equal axis scaling).
   - Panel B: Bode plot ($\log(\text{Frequency})$ vs magnitude $|Z|$ and phase angle $\theta$).

### Recipe 7: 5,000,000-Point High-Speed Oscilloscope Waveform Inspection
1. Open raw binary / CSV sensor log with 5M+ samples.
2. Plotforge utilizes M4 extrema preservation rendering at 60 FPS.
3. Zoom in to transient spikes without memory bloat or UI lag.

---

## Section C: Chemistry & Spectroscopy

### Recipe 8: UV-Vis Beer-Lambert Standard Calibration Curve
1. Enter standard solution concentrations and measured absorbance at $\lambda_{max}$.
2. Perform **Analysis > Linear Fit** with zero-intercept option ($y = mx$).
3. Report molar extinction coefficient $\varepsilon$ and $95\%$ confidence band.

### Recipe 9: JCAMP-DX FTIR Spectrum Peak Picking
1. Import `.jdx` spectrum file.
2. Enable automatic baseline subtraction (Savitzky-Golay derivative or rubber-band baseline).
3. Run automated peak finder with threshold sensitivity to label characteristic functional group wavenumbers ($\text{cm}^{-1}$).

---

## Section D: Quality & Industrial Engineering

### Recipe 10: Statistical Process Control (SPC) $\bar{X}-R$ Charts
1. Select subgrouped manufacturing measurement columns.
2. Run **Analysis > Engineering > SPC Control Charts**.
3. Upper Control Limit (UCL), Lower Control Limit (LCL), and Centerline ($\bar{X}$) are drawn according to ASTM/ISO standards.
4. Points violating Nelson Rule 1 ($> 3\sigma$ from centerline) are highlighted in red.

### Recipe 11: Process Capability Index ($C_p, C_{pk}, \text{PPM}$)
1. Enter production tolerance limits: Lower Spec Limit (LSL) and Upper Spec Limit (USL).
2. Run Capability Analysis to compute $C_p$ (potential capability) and $C_{pk}$ (actual capability considering process centering).

### Recipe 12: 2-Parameter Weibull Failure Probability Analysis
1. Load component operating hours to failure.
2. Estimate Weibull Shape ($\beta$) and Scale ($\eta$) parameters using maximum likelihood estimation.
3. Plot Cumulative Distribution Function on log-log Weibull probability paper.

---

## Section E: Automation & Output

### Recipe 13: Direct Vector EMF+ Copy-Paste to PowerPoint
1. On any graph, press `Ctrl+Shift+C` (Copy Page as Vector).
2. Switch to Microsoft PowerPoint and press `Ctrl+V`.
3. Right-click and choose "Convert to Shape" to ungroup text, legends, and curves as editable native Office shapes!

### Recipe 14: Batch Processing 100 Run Files with Saved Template
1. Create and style a master plot; save as `MasterFigure.pft`.
2. Open **Tools > Batch Processing**.
3. Select target directory of 100 CSV data files.
4. Plotforge automatically generates 100 publication-ready PDF figures in seconds.
