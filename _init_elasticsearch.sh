#!/bin/sh
set -eu

ELASTICSEARCH_URL="${ELASTICSEARCH_URL:-http://elasticsearch:9200}"
INDEX_NAME="${INDEX_NAME:-roles}"
USER_INDEX_NAME="${USER_INDEX_NAME:-users}"
POST_INDEX_NAME="${POST_INDEX_NAME:-posts}"
CATEGORY_INDEX_NAME="${CATEGORY_INDEX_NAME:-categories}"
SERIES_INDEX_NAME="${SERIES_INDEX_NAME:-series}"
TAG_INDEX_NAME="${TAG_INDEX_NAME:-tags}"
SHORT_LINK_INDEX_NAME="${SHORT_LINK_INDEX_NAME:-short-links}"
NEWSLETTER_SUBSCRIPTION_INDEX_NAME="${NEWSLETTER_SUBSCRIPTION_INDEX_NAME:-newsletter-subscriptions}"
TELEGRAM_SUBSCRIPTION_INDEX_NAME="${TELEGRAM_SUBSCRIPTION_INDEX_NAME:-telegram-subscriptions}"
BROADCAST_JOB_INDEX_NAME="${BROADCAST_JOB_INDEX_NAME:-broadcast-jobs}"

until curl --fail --silent "${ELASTICSEARCH_URL}" >/dev/null; do
    echo "Waiting for Elasticsearch at ${ELASTICSEARCH_URL}..."
    sleep 3
done

status="$(curl --silent --output /dev/null --write-out '%{http_code}' --head "${ELASTICSEARCH_URL}/${INDEX_NAME}")"
if [ "${status}" = "200" ]; then
    echo "Elasticsearch index ${INDEX_NAME} already exists."
else
    curl --fail --silent --show-error \
    -X PUT \
    -H 'Content-Type: application/json' \
    "${ELASTICSEARCH_URL}/${INDEX_NAME}" \
    --data @- <<'JSON'
{
  "settings": {
    "index": {
      "number_of_shards": 1,
      "number_of_replicas": 0,
      "refresh_interval": "3s",
      "max_result_window": 10000,
      "max_ngram_diff": 253
    },
    "analysis": {
      "char_filter": {
        "vietnamese_char_filter": {
          "type": "mapping",
          "mappings": ["đ => d", "Đ => D"]
        }
      },
      "filter": {
        "edge_ngram_2_20": {"type": "edge_ngram", "min_gram": 2, "max_gram": 20, "preserve_original": true},
        "edge_ngram_2_255": {"type": "edge_ngram", "min_gram": 2, "max_gram": 255, "preserve_original": true},
        "ngram_2_20": {"type": "ngram", "min_gram": 2, "max_gram": 20, "preserve_original": true},
        "ascii_folding": {"type": "asciifolding", "preserve_original": false}
      },
      "normalizer": {
        "keyword_lowercase": {
          "type": "custom",
          "char_filter": ["vietnamese_char_filter"],
          "filter": ["lowercase", "ascii_folding"]
        }
      },
      "analyzer": {
        "keyword_folding": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "keyword", "filter": ["lowercase", "ascii_folding"]},
        "standard_folding": {"type": "custom", "char_filter": ["html_strip", "vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding"]},
        "search_folding": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "whitespace", "filter": ["lowercase", "ascii_folding"]},
        "prefix_2_20": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding", "edge_ngram_2_20"]},
        "prefix_2_255": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "whitespace", "filter": ["lowercase", "ascii_folding", "edge_ngram_2_255"]},
        "suffix_2_20": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding", "reverse", "edge_ngram_2_20", "reverse"]},
        "ngram_2_20": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding", "ngram_2_20"]},
        "email_prefix": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "uax_url_email", "filter": ["lowercase", "ascii_folding", "edge_ngram_2_255"]}
      }
    }
  },
  "mappings": {
    "dynamic": false,
    "_source": {"enabled": true},
    "properties": {
      "id": {"type": "long"},
      "code": {
        "type": "text",
        "analyzer": "prefix_2_20",
        "search_analyzer": "search_folding",
        "fields": {"keyword": {"type": "keyword"}}
      },
      "name": {
        "type": "text",
        "analyzer": "prefix_2_255",
        "search_analyzer": "search_folding",
        "fields": {
          "keyword": {"type": "keyword", "ignore_above": 256},
          "standard": {"type": "text"}
        }
      },
      "description": {"type": "text"},
      "isSystem": {"type": "boolean"},
      "isActive": {"type": "boolean"},
      "createdAt": {"type": "date"},
      "updatedAt": {"type": "date"}
    }
  }
}
JSON

    echo
    echo "Elasticsearch index ${INDEX_NAME} created successfully."
fi

status="$(curl --silent --output /dev/null --write-out '%{http_code}' --head "${ELASTICSEARCH_URL}/${NEWSLETTER_SUBSCRIPTION_INDEX_NAME}")"
if [ "${status}" = "200" ]; then
    echo "Elasticsearch index ${NEWSLETTER_SUBSCRIPTION_INDEX_NAME} already exists."
else
    curl --fail --silent --show-error \
        -X PUT \
        -H 'Content-Type: application/json' \
        "${ELASTICSEARCH_URL}/${NEWSLETTER_SUBSCRIPTION_INDEX_NAME}" \
        --data @- <<'JSON'
{
  "settings": {
    "index": {
      "number_of_shards": 1,
      "number_of_replicas": 0,
      "refresh_interval": "3s",
      "max_result_window": 10000,
      "max_ngram_diff": 253
    },
    "analysis": {
      "char_filter": {
        "vietnamese_char_filter": {
          "type": "mapping",
          "mappings": ["đ => d", "Đ => D"]
        }
      },
      "filter": {
        "edge_ngram_2_255": {
          "type": "edge_ngram",
          "min_gram": 2,
          "max_gram": 255,
          "preserve_original": true
        },
        "ascii_folding": {
          "type": "asciifolding",
          "preserve_original": false
        }
      },
      "normalizer": {
        "keyword_lowercase": {
          "type": "custom",
          "char_filter": ["vietnamese_char_filter"],
          "filter": ["lowercase", "ascii_folding"]
        }
      },
      "analyzer": {
        "search_folding": {
          "type": "custom",
          "char_filter": ["vietnamese_char_filter"],
          "tokenizer": "whitespace",
          "filter": ["lowercase", "ascii_folding"]
        },
        "email_prefix": {
          "type": "custom",
          "char_filter": ["vietnamese_char_filter"],
          "tokenizer": "uax_url_email",
          "filter": ["lowercase", "ascii_folding", "edge_ngram_2_255"]
        }
      }
    }
  },
  "mappings": {
    "dynamic": false,
    "_source": {"enabled": true},
    "properties": {
      "id": {"type": "long"},
      "email": {
        "type": "text",
        "analyzer": "email_prefix",
        "search_analyzer": "search_folding",
        "fields": {
          "keyword": {
            "type": "keyword",
            "normalizer": "keyword_lowercase",
            "ignore_above": 320
          }
        }
      },
      "emailSearch": {"type": "wildcard"},
      "isActive": {"type": "boolean"},
      "subscribedAt": {"type": "date"},
      "unsubscribedAt": {"type": "date"},
      "createdAt": {"type": "date"},
      "updatedAt": {"type": "date"}
    }
  }
}
JSON

    echo
    echo "Elasticsearch index ${NEWSLETTER_SUBSCRIPTION_INDEX_NAME} created successfully."
fi

status="$(curl --silent --output /dev/null --write-out '%{http_code}' --head "${ELASTICSEARCH_URL}/${TELEGRAM_SUBSCRIPTION_INDEX_NAME}")"
if [ "${status}" = "200" ]; then
    echo "Elasticsearch index ${TELEGRAM_SUBSCRIPTION_INDEX_NAME} already exists."
else
    curl --fail --silent --show-error \
        -X PUT \
        -H 'Content-Type: application/json' \
        "${ELASTICSEARCH_URL}/${TELEGRAM_SUBSCRIPTION_INDEX_NAME}" \
        --data @- <<'JSON'
{
  "settings": {
    "index": {
      "number_of_shards": 1,
      "number_of_replicas": 0,
      "refresh_interval": "3s",
      "max_result_window": 10000,
      "max_ngram_diff": 253
    },
    "analysis": {
      "char_filter": {
        "vietnamese_char_filter": {
          "type": "mapping",
          "mappings": ["đ => d", "Đ => D"]
        }
      },
      "filter": {
        "edge_ngram_2_20": {"type": "edge_ngram", "min_gram": 2, "max_gram": 20, "preserve_original": true},
        "edge_ngram_2_255": {"type": "edge_ngram", "min_gram": 2, "max_gram": 255, "preserve_original": true},
        "ascii_folding": {"type": "asciifolding", "preserve_original": false}
      },
      "normalizer": {
        "keyword_lowercase": {
          "type": "custom",
          "char_filter": ["vietnamese_char_filter"],
          "filter": ["lowercase", "ascii_folding"]
        }
      },
      "analyzer": {
        "search_folding": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "whitespace", "filter": ["lowercase", "ascii_folding"]},
        "prefix_2_20": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding", "edge_ngram_2_20"]},
        "prefix_2_255": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "whitespace", "filter": ["lowercase", "ascii_folding", "edge_ngram_2_255"]}
      }
    }
  },
  "mappings": {
    "dynamic": false,
    "_source": {"enabled": true},
    "properties": {
      "id": {"type": "long"},
      "userId": {"type": "long"},
      "telegramUserId": {"type": "long"},
      "telegramUsername": {"type": "text", "analyzer": "prefix_2_20", "search_analyzer": "search_folding"},
      "telegramUsernameSearch": {"type": "wildcard"},
      "firstName": {"type": "text", "analyzer": "prefix_2_255", "search_analyzer": "search_folding"},
      "firstNameSearch": {"type": "wildcard"},
      "lastName": {"type": "text", "analyzer": "prefix_2_255", "search_analyzer": "search_folding"},
      "lastNameSearch": {"type": "wildcard"},
      "languageCode": {"type": "keyword", "normalizer": "keyword_lowercase", "ignore_above": 20},
      "isActive": {"type": "boolean"},
      "subscribedAt": {"type": "date"},
      "unsubscribedAt": {"type": "date"},
      "createdAt": {"type": "date"},
      "updatedAt": {"type": "date"}
    }
  }
}
JSON

    echo
    echo "Elasticsearch index ${TELEGRAM_SUBSCRIPTION_INDEX_NAME} created successfully."
fi

status="$(curl --silent --output /dev/null --write-out '%{http_code}' --head "${ELASTICSEARCH_URL}/${BROADCAST_JOB_INDEX_NAME}")"
if [ "${status}" = "200" ]; then
    echo "Elasticsearch index ${BROADCAST_JOB_INDEX_NAME} already exists."
else
    curl --fail --silent --show-error \
        -X PUT \
        -H 'Content-Type: application/json' \
        "${ELASTICSEARCH_URL}/${BROADCAST_JOB_INDEX_NAME}" \
        --data @- <<'JSON'
{
  "settings": {
    "index": {
      "number_of_shards": 1,
      "number_of_replicas": 0,
      "refresh_interval": "3s",
      "max_result_window": 10000,
      "max_ngram_diff": 253
    },
    "analysis": {
      "char_filter": {
        "vietnamese_char_filter": {
          "type": "mapping",
          "mappings": ["đ => d", "Đ => D"]
        }
      },
      "filter": {
        "ascii_folding": {"type": "asciifolding", "preserve_original": false}
      },
      "normalizer": {
        "keyword_lowercase": {
          "type": "custom",
          "char_filter": ["vietnamese_char_filter"],
          "filter": ["lowercase", "ascii_folding"]
        }
      },
      "analyzer": {
        "standard_folding": {
          "type": "custom",
          "char_filter": ["html_strip", "vietnamese_char_filter"],
          "tokenizer": "standard",
          "filter": ["lowercase", "ascii_folding"]
        }
      }
    }
  },
  "mappings": {
    "dynamic": false,
    "_source": {"enabled": true},
    "properties": {
      "id": {"type": "long"},
      "requestedBy": {"type": "long"},
      "status": {"type": "keyword", "normalizer": "keyword_lowercase", "ignore_above": 20},
      "progress": {"type": "long"},
      "attempts": {"type": "integer"},
      "isScheduled": {"type": "boolean"},
      "scheduledAt": {"type": "date"},
      "createdAt": {"type": "date"},
      "updatedAt": {"type": "date"},
      "startedAt": {"type": "date"},
      "completedAt": {"type": "date"},
      "channel": {"type": "keyword", "normalizer": "keyword_lowercase", "ignore_above": 50},
      "subject": {"type": "text", "analyzer": "standard_folding", "search_analyzer": "standard_folding"},
      "recipientCount": {"type": "integer"}
    }
  }
}
JSON

    echo
    echo "Elasticsearch index ${BROADCAST_JOB_INDEX_NAME} created successfully."
fi

status="$(curl --silent --output /dev/null --write-out '%{http_code}' --head "${ELASTICSEARCH_URL}/${USER_INDEX_NAME}")"
if [ "${status}" = "200" ]; then
    echo "Elasticsearch index ${USER_INDEX_NAME} already exists."
else
    curl --fail --silent --show-error \
        -X PUT \
        -H 'Content-Type: application/json' \
        "${ELASTICSEARCH_URL}/${USER_INDEX_NAME}" \
        --data @- <<'JSON'
{
    "settings": {
      "index": {
        "number_of_shards": 1,
        "number_of_replicas": 0,
        "refresh_interval": "3s",
        "max_result_window": 10000,
        "max_ngram_diff": 253
      },
      "analysis": {
        "char_filter": {
          "vietnamese_char_filter": {
            "type": "mapping",
            "mappings": ["đ => d", "Đ => D"]
          }
        },
        "filter": {
          "edge_ngram_2_20": {"type": "edge_ngram", "min_gram": 2, "max_gram": 20, "preserve_original": true},
          "edge_ngram_2_255": {"type": "edge_ngram", "min_gram": 2, "max_gram": 255, "preserve_original": true},
          "ngram_2_20": {"type": "ngram", "min_gram": 2, "max_gram": 20, "preserve_original": true},
          "ascii_folding": {"type": "asciifolding", "preserve_original": false}
        },
        "normalizer": {
          "keyword_lowercase": {
            "type": "custom",
            "char_filter": ["vietnamese_char_filter"],
            "filter": ["lowercase", "ascii_folding"]
          }
        },
        "analyzer": {
          "keyword_folding": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "keyword", "filter": ["lowercase", "ascii_folding"]},
          "standard_folding": {"type": "custom", "char_filter": ["html_strip", "vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding"]},
          "search_folding": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "whitespace", "filter": ["lowercase", "ascii_folding"]},
          "prefix_2_20": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding", "edge_ngram_2_20"]},
          "prefix_2_255": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "whitespace", "filter": ["lowercase", "ascii_folding", "edge_ngram_2_255"]},
          "suffix_2_20": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding", "reverse", "edge_ngram_2_20", "reverse"]},
          "ngram_2_20": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding", "ngram_2_20"]},
          "email_prefix": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "uax_url_email", "filter": ["lowercase", "ascii_folding", "edge_ngram_2_255"]}
        }
      }
    },
    "mappings": {
      "dynamic": false,
      "_source": {"enabled": true},
      "properties": {
        "id": {"type": "long"},
        "email": {
          "type": "text",
          "analyzer": "prefix_2_255",
          "search_analyzer": "search_folding",
          "fields": {"keyword": {"type": "keyword", "normalizer": "keyword_lowercase"}}
        },
        "username": {
          "type": "text",
          "analyzer": "prefix_2_20",
          "search_analyzer": "search_folding",
          "fields": {"keyword": {"type": "keyword", "normalizer": "keyword_lowercase"}}
        },
        "displayName": {
          "type": "text",
          "analyzer": "prefix_2_255",
          "search_analyzer": "search_folding",
          "fields": {"keyword": {"type": "keyword", "normalizer": "keyword_lowercase", "ignore_above": 255}}
        },
        "bio": {"type": "text", "analyzer": "standard_folding", "search_analyzer": "standard_folding"},
        "isActive": {"type": "boolean"},
        "roleIds": {"type": "long"},
        "roleCodes": {"type": "keyword", "normalizer": "keyword_lowercase"},
        "roleNames": {"type": "text", "analyzer": "standard_folding", "search_analyzer": "standard_folding"},
        "followers": {"type": "nested", "properties": {"userId": {"type": "long"}, "createdAt": {"type": "date"}}},
        "createdAt": {"type": "date", "format": "strict_date_optional_time||epoch_millis"},
        "updatedAt": {"type": "date", "format": "strict_date_optional_time||epoch_millis"}
      }
    }
  }
JSON

    echo
    echo "Elasticsearch index ${USER_INDEX_NAME} created successfully."
fi

status="$(curl --silent --output /dev/null --write-out '%{http_code}' --head "${ELASTICSEARCH_URL}/${POST_INDEX_NAME}")"
if [ "${status}" = "200" ]; then
    echo "Elasticsearch index ${POST_INDEX_NAME} already exists."
else
    curl --fail --silent --show-error \
        -X PUT \
        -H 'Content-Type: application/json' \
        "${ELASTICSEARCH_URL}/${POST_INDEX_NAME}" \
        --data @- <<'JSON'
{
  "settings": {
    "index": {"number_of_shards": 1, "number_of_replicas": 0, "refresh_interval": "3s", "max_result_window": 10000, "max_ngram_diff": 253},
    "analysis": {
      "char_filter": {"vietnamese_char_filter": {"type": "mapping", "mappings": ["đ => d", "Đ => D"]}},
      "filter": {
        "edge_ngram_2_20": {"type": "edge_ngram", "min_gram": 2, "max_gram": 20, "preserve_original": true},
        "edge_ngram_2_255": {"type": "edge_ngram", "min_gram": 2, "max_gram": 255, "preserve_original": true},
        "ngram_2_20": {"type": "ngram", "min_gram": 2, "max_gram": 20, "preserve_original": true},
        "ascii_folding": {"type": "asciifolding", "preserve_original": false}
      },
      "normalizer": {"keyword_lowercase": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "filter": ["lowercase", "ascii_folding"]}},
      "analyzer": {
        "keyword_folding": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "keyword", "filter": ["lowercase", "ascii_folding"]},
        "standard_folding": {"type": "custom", "char_filter": ["html_strip", "vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding"]},
        "search_folding": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "whitespace", "filter": ["lowercase", "ascii_folding"]},
        "prefix_2_20": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding", "edge_ngram_2_20"]},
        "prefix_2_255": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "whitespace", "filter": ["lowercase", "ascii_folding", "edge_ngram_2_255"]},
        "suffix_2_20": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding", "reverse", "edge_ngram_2_20", "reverse"]},
        "ngram_2_20": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding", "ngram_2_20"]},
        "email_prefix": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "uax_url_email", "filter": ["lowercase", "ascii_folding", "edge_ngram_2_255"]}
      }
    }
  },
  "mappings": {
    "dynamic": false,
    "_source": {"enabled": true},
    "properties": {
      "id": {"type": "long"},
      "authorId": {"type": "long"},
      "categoryId": {"type": "long"},
      "categoryName": {"type": "text"},
      "categoryIds": {"type": "long"},
      "categorySlugs": {"type": "keyword", "normalizer": "keyword_lowercase"},
      "summary": {"type": "text"},
      "title": {"type": "text", "analyzer": "prefix_2_255", "search_analyzer": "search_folding"},
      "slug": {"type": "keyword"},
      "status": {"type": "keyword"},
      "viewCount": {"type": "long"},
      "readingTimeMinutes": {"type": "integer"},
      "isFeatured": {"type": "boolean"},
      "tagIds": {"type": "long"},
      "tagNames": {"type": "text"},
      "tagSlugs": {"type": "keyword", "normalizer": "keyword_lowercase"},
      "tagNamesExact": {"type": "keyword", "normalizer": "keyword_lowercase"},
      "seriesIds": {"type": "long"},
      "seriesTitles": {"type": "text"},
      "savedBy": {"type": "nested", "properties": {"userId": {"type": "long"}, "savedAt": {"type": "date"}}},
      "viewedBy": {"type": "nested", "properties": {"userId": {"type": "long"}, "viewedAt": {"type": "date"}, "readingProgress": {"type": "integer"}}},
      "publishedAt": {"type": "date"},
      "createdAt": {"type": "date"},
      "updatedAt": {"type": "date"}
    }
  }
}
JSON

    echo
    echo "Elasticsearch index ${POST_INDEX_NAME} created successfully."
fi

status="$(curl --silent --output /dev/null --write-out '%{http_code}' --head "${ELASTICSEARCH_URL}/${CATEGORY_INDEX_NAME}")"
if [ "${status}" = "200" ]; then
    echo "Elasticsearch index ${CATEGORY_INDEX_NAME} already exists."
else
    curl --fail --silent --show-error \
        -X PUT \
        -H 'Content-Type: application/json' \
        "${ELASTICSEARCH_URL}/${CATEGORY_INDEX_NAME}" \
        --data @- <<'JSON'
{
  "settings": {
    "index": {"number_of_shards": 1, "number_of_replicas": 0, "refresh_interval": "3s", "max_result_window": 10000, "max_ngram_diff": 253},
    "analysis": {
      "char_filter": {"vietnamese_char_filter": {"type": "mapping", "mappings": ["đ => d", "Đ => D"]}},
      "filter": {
        "edge_ngram_2_255": {"type": "edge_ngram", "min_gram": 2, "max_gram": 255, "preserve_original": true},
        "ascii_folding": {"type": "asciifolding", "preserve_original": false}
      },
      "normalizer": {"keyword_lowercase": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "filter": ["lowercase", "ascii_folding"]}},
      "analyzer": {
        "standard_folding": {"type": "custom", "char_filter": ["html_strip", "vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding"]},
        "search_folding": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "whitespace", "filter": ["lowercase", "ascii_folding"]},
        "prefix_2_255": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "whitespace", "filter": ["lowercase", "ascii_folding", "edge_ngram_2_255"]}
      }
    }
  },
  "mappings": {
    "dynamic": false,
    "_source": {"enabled": true},
    "properties": {
      "id": {"type": "long"},
      "name": {"type": "text", "analyzer": "prefix_2_255", "search_analyzer": "search_folding", "fields": {"keyword": {"type": "keyword", "normalizer": "keyword_lowercase", "ignore_above": 255}}},
      "slug": {"type": "text", "analyzer": "prefix_2_255", "search_analyzer": "search_folding", "fields": {"keyword": {"type": "keyword", "normalizer": "keyword_lowercase"}}},
      "description": {"type": "text", "analyzer": "standard_folding", "search_analyzer": "standard_folding"},
      "parentId": {"type": "long"},
      "parentName": {"type": "text", "analyzer": "standard_folding", "search_analyzer": "standard_folding"},
      "sortOrder": {"type": "integer"},
      "isActive": {"type": "boolean"},
      "createdAt": {"type": "date", "format": "strict_date_optional_time||epoch_millis"},
      "updatedAt": {"type": "date", "format": "strict_date_optional_time||epoch_millis"}
    }
  }
}
JSON

    echo
    echo "Elasticsearch index ${CATEGORY_INDEX_NAME} created successfully."
fi

status="$(curl --silent --output /dev/null --write-out '%{http_code}' --head "${ELASTICSEARCH_URL}/${SERIES_INDEX_NAME}")"
if [ "${status}" = "200" ]; then
    echo "Elasticsearch index ${SERIES_INDEX_NAME} already exists."
else
    curl --fail --silent --show-error \
        -X PUT \
        -H 'Content-Type: application/json' \
        "${ELASTICSEARCH_URL}/${SERIES_INDEX_NAME}" \
        --data @- <<'JSON'
{
  "settings": {
    "index": {"number_of_shards": 1, "number_of_replicas": 0, "refresh_interval": "3s", "max_result_window": 10000, "max_ngram_diff": 253},
    "analysis": {
      "char_filter": {"vietnamese_char_filter": {"type": "mapping", "mappings": ["đ => d", "Đ => D"]}},
      "filter": {
        "edge_ngram_2_255": {"type": "edge_ngram", "min_gram": 2, "max_gram": 255, "preserve_original": true},
        "ascii_folding": {"type": "asciifolding", "preserve_original": false}
      },
      "normalizer": {"keyword_lowercase": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "filter": ["lowercase", "ascii_folding"]}},
      "analyzer": {
        "standard_folding": {"type": "custom", "char_filter": ["html_strip", "vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding"]},
        "search_folding": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "whitespace", "filter": ["lowercase", "ascii_folding"]},
        "prefix_2_255": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "whitespace", "filter": ["lowercase", "ascii_folding", "edge_ngram_2_255"]}
      }
    }
  },
  "mappings": {
    "dynamic": false,
    "_source": {"enabled": true},
    "properties": {
      "id": {"type": "long"},
      "title": {"type": "text", "analyzer": "prefix_2_255", "search_analyzer": "search_folding", "fields": {"keyword": {"type": "keyword", "normalizer": "keyword_lowercase", "ignore_above": 255}}},
      "slug": {"type": "text", "analyzer": "prefix_2_255", "search_analyzer": "search_folding", "fields": {"keyword": {"type": "keyword", "normalizer": "keyword_lowercase"}}},
      "description": {"type": "text", "analyzer": "standard_folding", "search_analyzer": "standard_folding"},
      "coverMediaId": {"type": "long"},
      "isActive": {"type": "boolean"},
      "createdAt": {"type": "date", "format": "strict_date_optional_time||epoch_millis"},
      "updatedAt": {"type": "date", "format": "strict_date_optional_time||epoch_millis"}
    }
  }
}
JSON

    echo
    echo "Elasticsearch index ${SERIES_INDEX_NAME} created successfully."
fi

status="$(curl --silent --output /dev/null --write-out '%{http_code}' --head "${ELASTICSEARCH_URL}/${TAG_INDEX_NAME}")"
if [ "${status}" = "200" ]; then
    echo "Elasticsearch index ${TAG_INDEX_NAME} already exists."
else
    curl --fail --silent --show-error \
        -X PUT \
        -H 'Content-Type: application/json' \
        "${ELASTICSEARCH_URL}/${TAG_INDEX_NAME}" \
        --data @- <<'JSON'
{
  "settings": {
    "index": {"number_of_shards": 1, "number_of_replicas": 0, "refresh_interval": "3s", "max_result_window": 10000, "max_ngram_diff": 253},
    "analysis": {
      "char_filter": {"vietnamese_char_filter": {"type": "mapping", "mappings": ["đ => d", "Đ => D"]}},
      "filter": {
        "edge_ngram_2_255": {"type": "edge_ngram", "min_gram": 2, "max_gram": 255, "preserve_original": true},
        "ascii_folding": {"type": "asciifolding", "preserve_original": false}
      },
      "normalizer": {"keyword_lowercase": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "filter": ["lowercase", "ascii_folding"]}},
      "analyzer": {
        "standard_folding": {"type": "custom", "char_filter": ["html_strip", "vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding"]},
        "search_folding": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "whitespace", "filter": ["lowercase", "ascii_folding"]},
        "prefix_2_255": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "whitespace", "filter": ["lowercase", "ascii_folding", "edge_ngram_2_255"]}
      }
    }
  },
  "mappings": {
    "dynamic": false,
    "_source": {"enabled": true},
    "properties": {
      "id": {"type": "long"},
      "name": {"type": "text", "analyzer": "prefix_2_255", "search_analyzer": "search_folding", "fields": {"keyword": {"type": "keyword", "normalizer": "keyword_lowercase", "ignore_above": 255}}},
      "slug": {"type": "text", "analyzer": "prefix_2_255", "search_analyzer": "search_folding", "fields": {"keyword": {"type": "keyword", "normalizer": "keyword_lowercase"}}},
      "description": {"type": "text", "analyzer": "standard_folding", "search_analyzer": "standard_folding"},
      "isActive": {"type": "boolean"},
      "createdAt": {"type": "date", "format": "strict_date_optional_time||epoch_millis"},
      "updatedAt": {"type": "date", "format": "strict_date_optional_time||epoch_millis"}
    }
  }
}
JSON

    echo
    echo "Elasticsearch index ${TAG_INDEX_NAME} created successfully."
fi

status="$(curl --silent --output /dev/null --write-out '%{http_code}' --head "${ELASTICSEARCH_URL}/${SHORT_LINK_INDEX_NAME}")"
if [ "${status}" = "200" ]; then
    echo "Elasticsearch index ${SHORT_LINK_INDEX_NAME} already exists."
else
    curl --fail --silent --show-error \
        -X PUT \
        -H 'Content-Type: application/json' \
        "${ELASTICSEARCH_URL}/${SHORT_LINK_INDEX_NAME}" \
        --data @- <<'JSON'
{
  "settings": {
    "index": {"number_of_shards": 1, "number_of_replicas": 0, "refresh_interval": "3s", "max_result_window": 10000, "max_ngram_diff": 253},
    "analysis": {
      "char_filter": {"vietnamese_char_filter": {"type": "mapping", "mappings": ["đ => d", "Đ => D"]}},
      "filter": {
        "edge_ngram_2_255": {"type": "edge_ngram", "min_gram": 2, "max_gram": 255, "preserve_original": true},
        "ascii_folding": {"type": "asciifolding", "preserve_original": false}
      },
      "normalizer": {"keyword_lowercase": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "filter": ["lowercase", "ascii_folding"]}},
      "analyzer": {
        "standard_folding": {"type": "custom", "char_filter": ["html_strip", "vietnamese_char_filter"], "tokenizer": "standard", "filter": ["lowercase", "ascii_folding"]},
        "search_folding": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "whitespace", "filter": ["lowercase", "ascii_folding"]},
        "prefix_2_255": {"type": "custom", "char_filter": ["vietnamese_char_filter"], "tokenizer": "whitespace", "filter": ["lowercase", "ascii_folding", "edge_ngram_2_255"]}
      }
    }
  },
  "mappings": {
    "dynamic": false,
    "_source": {"enabled": true},
    "properties": {
      "id": {"type": "long"},
      "codeSearch": {"type": "wildcard"},
      "targetType": {"type": "keyword", "normalizer": "keyword_lowercase", "ignore_above": 255},
      "targetId": {"type": "long"},
      "targetUrlSearch": {"type": "wildcard"},
      "targetLabel": {"type": "text", "analyzer": "prefix_2_255", "search_analyzer": "search_folding"},
      "targetLabelSearch": {"type": "wildcard"},
      "targetSlugSearch": {"type": "wildcard"},
      "isShared": {"type": "boolean"},
      "note": {"type": "text", "analyzer": "prefix_2_255", "search_analyzer": "search_folding"},
      "noteSearch": {"type": "wildcard"},
      "utmSource": {"type": "keyword", "normalizer": "keyword_lowercase", "ignore_above": 255},
      "utmMedium": {"type": "keyword", "normalizer": "keyword_lowercase", "ignore_above": 255},
      "utmCampaign": {"type": "text", "analyzer": "prefix_2_255", "search_analyzer": "search_folding"},
      "utmCampaignSearch": {"type": "wildcard"},
      "hasPassword": {"type": "boolean"},
      "expiresAt": {"type": "date", "format": "strict_date_optional_time||epoch_millis"},
      "isActive": {"type": "boolean"},
      "clickCount": {"type": "long"},
      "createdBy": {"type": "long"},
      "createdAt": {"type": "date", "format": "strict_date_optional_time||epoch_millis"},
      "updatedAt": {"type": "date", "format": "strict_date_optional_time||epoch_millis"}
    }
  }
}
JSON

    echo
    echo "Elasticsearch index ${SHORT_LINK_INDEX_NAME} created successfully."
fi
