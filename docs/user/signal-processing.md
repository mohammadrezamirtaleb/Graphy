# Signal processing

Analysis Studio includes centered moving average, median filtering, numerical
derivatives, cumulative integrals, and Fourier amplitude spectra. Use a positive
odd smoothing window. Moving-average edges are truncated and missing NaNs are
omitted. Coordinate-based kernels require finite, strictly increasing X.

`SignalProcessing.Interpolate` performs linear interpolation without extrapolation.
`Convolve` returns full discrete convolution; `FindPeaks` finds strict local maxima
above a height threshold, excluding endpoints and plateaus.

FFT inputs must be uniformly spaced and have power-of-two length. The studio
displays one-sided amplitude with a rectangular window and no zero padding.
The API also provides an in-place complex inverse transform normalized by 1/N.
Savitzky–Golay/LOWESS, baseline correction, spectrograms, and 2D operations remain
tracked separately in P4-08.
