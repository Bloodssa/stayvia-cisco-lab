(() => {
    const TOKEN_NAMES = ['--chart-1', '--chart-2', '--chart-3', '--chart-4', '--chart-5', '--chart-6'];

    function readToken(name, fallback) {
        const val = getComputedStyle(document.documentElement).getPropertyValue(name).trim();
        return val || fallback;
    }

    function formatPeso(value) {
        return new Intl.NumberFormat('en-PH', {
            style: 'currency',
            currency: 'PHP',
            minimumFractionDigits: 2,
            maximumFractionDigits: 2
        }).format(value);
    }

    function formatCompactPeso(value) {
        if (value >= 1000000) return '₱' + (value / 1000000).toFixed(1).replace(/\.0$/, '') + 'M';
        if (value >= 1000) return '₱' + (value / 1000).toFixed(1).replace(/\.0$/, '') + 'k';
        return '₱' + Math.round(value);
    }

    function initStayviaCharts() {
        if (typeof window.Chart === 'undefined') return;

        const palette = TOKEN_NAMES.map((t, i) => readToken(t, ['#171717', '#0f2d1c', '#6f8f00', '#8a8f88', '#4f6470', '#b08a4e'][i]));
        const borderColor = readToken('--color-border', '#e4e6e3');
        const mutedColor = readToken('--color-muted', '#66706a');
        const textColor = readToken('--color-text', '#171717');

        document.querySelectorAll('canvas[data-stayvia-chart]').forEach((canvas) => {
            const existing = window.Chart.getChart(canvas);
            if (existing) existing.destroy();

            let payload;
            try {
                payload = JSON.parse(canvas.dataset.stayviaChart || '{}');
            } catch {
                return;
            }

            if (!payload.labels || !payload.series || payload.series.length === 0) return;

            const datasets = payload.series.map((s, idx) => {
                const color = palette[idx % palette.length];
                return {
                    label: s.name,
                    data: s.values,
                    borderColor: color,
                    backgroundColor: color,
                    borderWidth: 2.25,
                    pointRadius: 3.5,
                    pointHoverRadius: 6,
                    pointBackgroundColor: color,
                    pointBorderColor: '#ffffff',
                    pointBorderWidth: 1.5,
                    tension: 0.2,
                    fill: false
                };
            });

            new window.Chart(canvas, {
                type: 'line',
                data: {
                    labels: payload.labels,
                    datasets: datasets
                },
                options: {
                    responsive: true,
                    maintainAspectRatio: false,
                    interaction: {
                        mode: 'index',
                        intersect: false
                    },
                    plugins: {
                        legend: {
                            display: true,
                            position: 'top',
                            align: 'start',
                            labels: {
                                color: textColor,
                                usePointStyle: true,
                                pointStyle: 'circle',
                                boxWidth: 8,
                                boxHeight: 8,
                                padding: 16,
                                font: {
                                    size: 13
                                }
                            }
                        },
                        tooltip: {
                            backgroundColor: textColor,
                            titleColor: '#ffffff',
                            bodyColor: '#ffffff',
                            padding: 10,
                            cornerRadius: 6,
                            callbacks: {
                                label: (ctx) => ` ${ctx.dataset.label}: ${formatPeso(ctx.parsed.y ?? 0)}`
                            }
                        }
                    },
                    scales: {
                        x: {
                            grid: {
                                display: false
                            },
                            border: {
                                color: borderColor
                            },
                            ticks: {
                                color: mutedColor,
                                font: {
                                    size: 12
                                }
                            }
                        },
                        y: {
                            beginAtZero: true,
                            border: {
                                display: false
                            },
                            grid: {
                                color: borderColor
                            },
                            ticks: {
                                color: mutedColor,
                                font: {
                                    size: 12
                                },
                                callback: (val) => formatCompactPeso(Number(val))
                            }
                        }
                    }
                }
            });
        });
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initStayviaCharts);
    } else {
        initStayviaCharts();
    }

    if (window.Blazor && typeof window.Blazor.addEventListener === 'function') {
        window.Blazor.addEventListener('enhancedload', initStayviaCharts);
    }
})();

