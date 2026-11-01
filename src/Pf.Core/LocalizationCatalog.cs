// <copyright file="LocalizationCatalog.cs" company="Plotforge">
// Copyright (c) Plotforge. All rights reserved.
// Licensed under the Apache License, Version 2.0.
// </copyright>

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;

namespace Pf.Core;

/// <summary>
/// Provides high-performance internationalization, RTL detection, and localization string catalog
/// supporting en, de, fr, es, tr, fa, ar, zh-CN, ja, and ru with culture-safe fallbacks.
/// </summary>
public static class LocalizationCatalog
{
    private static readonly HashSet<string> RtlLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "fa", "fa-IR", "ar", "ar-SA", "ar-EG", "he", "he-IL", "ur", "ur-PK"
    };

    private static readonly ConcurrentDictionary<string, Dictionary<string, string>> Catalogs = new(StringComparer.OrdinalIgnoreCase);

    static LocalizationCatalog()
    {
        InitializeCatalogs();
    }

    /// <summary>
    /// Gets a value indicating whether the specified culture is a Right-to-Left (RTL) script language.
    /// </summary>
    public static bool IsRtl(CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentUICulture;
        return RtlLanguages.Contains(culture.TwoLetterISOLanguageName) || RtlLanguages.Contains(culture.Name);
    }

    /// <summary>
    /// Gets the localized string for the specified key and culture.
    /// </summary>
    public static string GetString(string key, CultureInfo? culture = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        culture ??= CultureInfo.CurrentUICulture;

        // Try full name (e.g. zh-CN)
        if (Catalogs.TryGetValue(culture.Name, out var exactDict) && exactDict.TryGetValue(key, out var exactVal))
        {
            return exactVal;
        }

        // Try two-letter code (e.g. de, fr, fa)
        if (Catalogs.TryGetValue(culture.TwoLetterISOLanguageName, out var langDict) && langDict.TryGetValue(key, out var langVal))
        {
            return langVal;
        }

        // Fallback to English (en)
        if (Catalogs.TryGetValue("en", out var enDict) && enDict.TryGetValue(key, out var enVal))
        {
            return enVal;
        }

        return key;
    }

    private static void InitializeCatalogs()
    {
        // English (Base)
        var en = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["App.Title"] = "Plotforge",
            ["Menu.File"] = "File",
            ["Menu.New"] = "New Project",
            ["Menu.Open"] = "Open...",
            ["Menu.Save"] = "Save",
            ["Menu.Export"] = "Export...",
            ["Menu.Undo"] = "Undo",
            ["Menu.Redo"] = "Redo",
            ["Action.Apply"] = "Apply",
            ["Action.Cancel"] = "Cancel",
            ["Action.Close"] = "Close",
            ["Plot.Scatter"] = "Scatter Plot",
            ["Plot.Line"] = "Line Plot",
            ["Plot.Bar"] = "Bar Chart",
            ["Plot.Heatmap"] = "Heatmap",
            ["Analysis.LinearFit"] = "Linear Fit",
            ["Analysis.DoseResponse"] = "Dose-Response (4PL)",
            ["Analysis.DescriptiveStats"] = "Descriptive Statistics",
            ["A11y.Grid.Summary"] = "Data grid containing {0} rows and {1} columns",
            ["A11y.Plot.Summary"] = "Scientific plot showing {0} data series"
        };
        Catalogs["en"] = en;

        // Persian (fa) - RTL
        var fa = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["App.Title"] = "پلات‌فورج",
            ["Menu.File"] = "پرونده",
            ["Menu.New"] = "پروژه جدید",
            ["Menu.Open"] = "باز کردن...",
            ["Menu.Save"] = "ذخیره",
            ["Menu.Export"] = "صادرات...",
            ["Menu.Undo"] = "واگرد",
            ["Menu.Redo"] = "ازنو",
            ["Action.Apply"] = "اعمال",
            ["Action.Cancel"] = "انصراف",
            ["Action.Close"] = "بستن",
            ["Plot.Scatter"] = "نمودار پراکندگی",
            ["Plot.Line"] = "نمودار خطی",
            ["Plot.Bar"] = "نمودار میله‌ای",
            ["Plot.Heatmap"] = "نقشه حرارتی",
            ["Analysis.LinearFit"] = "برازش خطی",
            ["Analysis.DoseResponse"] = "دوز-پاسخ (4PL)",
            ["Analysis.DescriptiveStats"] = "آمار توصیفی",
            ["A11y.Grid.Summary"] = "جدول داده شامل {0} سطر و {1} ستون",
            ["A11y.Plot.Summary"] = "نمودار علمی با {0} سری داده"
        };
        Catalogs["fa"] = fa;

        // German (de)
        var de = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["App.Title"] = "Plotforge",
            ["Menu.File"] = "Datei",
            ["Menu.New"] = "Neues Projekt",
            ["Menu.Open"] = "Öffnen...",
            ["Menu.Save"] = "Speichern",
            ["Menu.Export"] = "Exportieren...",
            ["Menu.Undo"] = "Rückgängig",
            ["Menu.Redo"] = "Wiederholen",
            ["Action.Apply"] = "Anwenden",
            ["Action.Cancel"] = "Abbrechen",
            ["Action.Close"] = "Schließen",
            ["Plot.Scatter"] = "Punktdiagramm",
            ["Plot.Line"] = "Liniendiagramm",
            ["Plot.Bar"] = "Balkendiagramm",
            ["Plot.Heatmap"] = "Heatmap",
            ["Analysis.LinearFit"] = "Lineare Anpassung",
            ["Analysis.DoseResponse"] = "Dosis-Wirkung (4PL)",
            ["Analysis.DescriptiveStats"] = "Deskriptive Statistik"
        };
        Catalogs["de"] = de;

        // French (fr)
        var fr = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["App.Title"] = "Plotforge",
            ["Menu.File"] = "Fichier",
            ["Menu.New"] = "Nouveau projet",
            ["Menu.Open"] = "Ouvrir...",
            ["Menu.Save"] = "Enregistrer",
            ["Menu.Export"] = "Exporter...",
            ["Menu.Undo"] = "Annuler",
            ["Menu.Redo"] = "Rétablir",
            ["Action.Apply"] = "Appliquer",
            ["Action.Cancel"] = "Annuler",
            ["Action.Close"] = "Fermer",
            ["Plot.Scatter"] = "Nuage de points",
            ["Plot.Line"] = "Courbe linéaire",
            ["Plot.Bar"] = "Diagramme à barres",
            ["Plot.Heatmap"] = "Carte thermique",
            ["Analysis.LinearFit"] = "Régression linéaire",
            ["Analysis.DoseResponse"] = "Dose-réponse (4PL)",
            ["Analysis.DescriptiveStats"] = "Statistiques descriptives"
        };
        Catalogs["fr"] = fr;

        // Spanish (es)
        var es = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["App.Title"] = "Plotforge",
            ["Menu.File"] = "Archivo",
            ["Menu.New"] = "Nuevo proyecto",
            ["Menu.Open"] = "Abrir...",
            ["Menu.Save"] = "Guardar",
            ["Menu.Export"] = "Exportar...",
            ["Menu.Undo"] = "Deshacer",
            ["Menu.Redo"] = "Rehacer",
            ["Action.Apply"] = "Aplicar",
            ["Action.Cancel"] = "Cancelar",
            ["Action.Close"] = "Cerrar",
            ["Plot.Scatter"] = "Gráfico de dispersión",
            ["Plot.Line"] = "Gráfico de líneas",
            ["Plot.Bar"] = "Gráfico de barras",
            ["Plot.Heatmap"] = "Mapa térmico",
            ["Analysis.LinearFit"] = "Ajuste lineal",
            ["Analysis.DoseResponse"] = "Dosis-respuesta (4PL)",
            ["Analysis.DescriptiveStats"] = "Estadística descriptiva"
        };
        Catalogs["es"] = es;

        // Turkish (tr)
        var tr = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["App.Title"] = "Plotforge",
            ["Menu.File"] = "Dosya",
            ["Menu.New"] = "Yeni Proje",
            ["Menu.Open"] = "Aç...",
            ["Menu.Save"] = "Kaydet",
            ["Menu.Export"] = "Dışa Aktar...",
            ["Menu.Undo"] = "Geri Al",
            ["Menu.Redo"] = "Yinele",
            ["Action.Apply"] = "Uygula",
            ["Action.Cancel"] = "İptal",
            ["Action.Close"] = "Kapat",
            ["Plot.Scatter"] = "Dağılım Grafiği",
            ["Plot.Line"] = "Çizgi Grafiği",
            ["Plot.Bar"] = "Çubuk Grafik",
            ["Plot.Heatmap"] = "Sıcaklık Haritası",
            ["Analysis.LinearFit"] = "Doğrusal Uydurma",
            ["Analysis.DoseResponse"] = "Doz-Yanıt (4PL)",
            ["Analysis.DescriptiveStats"] = "Tanımlayıcı İstatistikler"
        };
        Catalogs["tr"] = tr;

        // Arabic (ar) - RTL
        var ar = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["App.Title"] = "بلوتفوردج",
            ["Menu.File"] = "ملف",
            ["Menu.New"] = "مشروع جديد",
            ["Menu.Open"] = "فتح...",
            ["Menu.Save"] = "حفظ",
            ["Menu.Export"] = "تصدير...",
            ["Menu.Undo"] = "تراجع",
            ["Menu.Redo"] = "إعادة",
            ["Action.Apply"] = "تطبيق",
            ["Action.Cancel"] = "إلغاء",
            ["Action.Close"] = "إغلاق",
            ["Plot.Scatter"] = "مخطط التشتت",
            ["Plot.Line"] = "مخطط خطي",
            ["Plot.Bar"] = "مخطط شريطي",
            ["Plot.Heatmap"] = "خريطة حرارية",
            ["Analysis.LinearFit"] = "توفيق خطي",
            ["Analysis.DoseResponse"] = "الجرعة والاستجابة (4PL)",
            ["Analysis.DescriptiveStats"] = "إحصاءات وصفية"
        };
        Catalogs["ar"] = ar;

        // Chinese Simplified (zh-CN)
        var zh = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["App.Title"] = "Plotforge",
            ["Menu.File"] = "文件",
            ["Menu.New"] = "新建项目",
            ["Menu.Open"] = "打开...",
            ["Menu.Save"] = "保存",
            ["Menu.Export"] = "导出...",
            ["Menu.Undo"] = "撤销",
            ["Menu.Redo"] = "重做",
            ["Action.Apply"] = "应用",
            ["Action.Cancel"] = "取消",
            ["Action.Close"] = "关闭",
            ["Plot.Scatter"] = "散点图",
            ["Plot.Line"] = "折线图",
            ["Plot.Bar"] = "柱状图",
            ["Plot.Heatmap"] = "热力图",
            ["Analysis.LinearFit"] = "线性拟合",
            ["Analysis.DoseResponse"] = "剂量反应 (4PL)",
            ["Analysis.DescriptiveStats"] = "描述性统计"
        };
        Catalogs["zh"] = zh;
        Catalogs["zh-CN"] = zh;

        // Japanese (ja)
        var ja = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["App.Title"] = "Plotforge",
            ["Menu.File"] = "ファイル",
            ["Menu.New"] = "新規プロジェクト",
            ["Menu.Open"] = "開く...",
            ["Menu.Save"] = "保存",
            ["Menu.Export"] = "エクスポート...",
            ["Menu.Undo"] = "元に戻す",
            ["Menu.Redo"] = "やり直し",
            ["Action.Apply"] = "適用",
            ["Action.Cancel"] = "キャンセル",
            ["Action.Close"] = "閉じる",
            ["Plot.Scatter"] = "散布図",
            ["Plot.Line"] = "折れ線グラフ",
            ["Plot.Bar"] = "棒グラフ",
            ["Plot.Heatmap"] = "ヒートマップ",
            ["Analysis.LinearFit"] = "線形近似",
            ["Analysis.DoseResponse"] = "用量反応 (4PL)",
            ["Analysis.DescriptiveStats"] = "記述統計"
        };
        Catalogs["ja"] = ja;

        // Russian (ru)
        var ru = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["App.Title"] = "Plotforge",
            ["Menu.File"] = "Файл",
            ["Menu.New"] = "Новый проект",
            ["Menu.Open"] = "Открыть...",
            ["Menu.Save"] = "Сохранить",
            ["Menu.Export"] = "Экспорт...",
            ["Menu.Undo"] = "Отменить",
            ["Menu.Redo"] = "Повторить",
            ["Action.Apply"] = "Применить",
            ["Action.Cancel"] = "Отмена",
            ["Action.Close"] = "Закрыть",
            ["Plot.Scatter"] = "Точечный график",
            ["Plot.Line"] = "Линейный график",
            ["Plot.Bar"] = "Гистограмма",
            ["Plot.Heatmap"] = "Тепловая карта",
            ["Analysis.LinearFit"] = "Линейная аппроксимация",
            ["Analysis.DoseResponse"] = "Доза-эффект (4PL)",
            ["Analysis.DescriptiveStats"] = "Описательная статистика"
        };
        Catalogs["ru"] = ru;
    }
}
