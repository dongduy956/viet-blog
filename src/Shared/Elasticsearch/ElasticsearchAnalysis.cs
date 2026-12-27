namespace Elasticsearch;

public static class ElasticsearchAnalysis
{
    public const string KeywordLowercaseNormalizer = "keyword_lowercase";
    public const string KeywordFoldingAnalyzer = "keyword_folding";
    public const string StandardFoldingAnalyzer = "standard_folding";
    public const string SearchFoldingAnalyzer = "search_folding";
    public const string PrefixShortAnalyzer = "prefix_2_20";
    public const string PrefixLongAnalyzer = "prefix_2_255";
    public const string SuffixShortAnalyzer = "suffix_2_20";
    public const string NgramAnalyzer = "ngram_2_20";
    public const string EmailPrefixAnalyzer = "email_prefix";

    public static object CreateDefault()
    {
        return new
        {
            char_filter = new Dictionary<string, object?>
            {
                ["vietnamese_char_filter"] = new
                {
                    type = "mapping",
                    mappings = new[] { "đ => d", "Đ => D" }
                }
            },
            filter = new Dictionary<string, object?>
            {
                ["edge_ngram_2_20"] = EdgeNgram(2, 20),
                ["edge_ngram_2_255"] = EdgeNgram(2, 255),
                ["ngram_2_20"] = Ngram(2, 20),
                ["ascii_folding"] = new
                {
                    type = "asciifolding",
                    preserve_original = false
                }
            },
            normalizer = new Dictionary<string, object?>
            {
                [KeywordLowercaseNormalizer] = new
                {
                    type = "custom",
                    char_filter = new[] { "vietnamese_char_filter" },
                    filter = new[] { "lowercase", "ascii_folding" }
                }
            },
            analyzer = new Dictionary<string, object?>
            {
                [KeywordFoldingAnalyzer] = Analyzer("keyword", ["lowercase", "ascii_folding"]),
                [StandardFoldingAnalyzer] = Analyzer("standard", ["lowercase", "ascii_folding"], ["html_strip", "vietnamese_char_filter"]),
                [SearchFoldingAnalyzer] = Analyzer("whitespace", ["lowercase", "ascii_folding"]),
                [PrefixShortAnalyzer] = Analyzer("standard", ["lowercase", "ascii_folding", "edge_ngram_2_20"]),
                [PrefixLongAnalyzer] = Analyzer("whitespace", ["lowercase", "ascii_folding", "edge_ngram_2_255"]),
                [SuffixShortAnalyzer] = Analyzer("standard", ["lowercase", "ascii_folding", "reverse", "edge_ngram_2_20", "reverse"]),
                [NgramAnalyzer] = Analyzer("standard", ["lowercase", "ascii_folding", "ngram_2_20"]),
                [EmailPrefixAnalyzer] = Analyzer("uax_url_email", ["lowercase", "ascii_folding", "edge_ngram_2_255"])
            }
        };
    }


    private static object EdgeNgram
    (
        int minGram,
        int maxGram
    ) =>
    new
    {
        type = "edge_ngram",
        min_gram = minGram,
        max_gram = maxGram,
        preserve_original = true
    };

    private static object Ngram
    (
        int minGram,
        int maxGram
    ) =>
    new
    {
        type = "ngram",
        min_gram = minGram,
        max_gram = maxGram,
        preserve_original = true
    };

    private static object Analyzer
    (
        string tokenizer,
        string[] filters,
        string[]? charFilters = null
    ) =>
    new
    {
        type = "custom",
        char_filter = charFilters ?? ["vietnamese_char_filter"],
        tokenizer,
        filter = filters
    };
}
