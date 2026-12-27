const BATCH_SIZE = 100;
const MAX_ENTRIES = 500;
const CACHE_MS = 60_000;

// Share in-flight lookups as well as recent results across overlapping feeds.
export function createPublicBatch<T>(fetchBatch: (ids: number[]) => Promise<Record<number, T>>) {
    const cache = new Map<number, { expires: number; value: Promise<T | undefined> }>();
    return async (ids: readonly number[]): Promise<Record<number, T>> => {
        const now = Date.now();
        const unique = [...new Set(ids.filter(id => Number.isSafeInteger(id) && id > 0))];
        const missing = unique.filter(id => (cache.get(id)?.expires ?? 0) <= now);
        for (let offset = 0; offset < missing.length; offset += BATCH_SIZE) {
            const batch = missing.slice(offset, offset + BATCH_SIZE);
            const response = fetchBatch(batch);
            for (const id of batch) {
                const value = response.then(items => items[id]);
                cache.delete(id);
                cache.set(id, { value, expires: now + CACHE_MS });
                value.catch(() => {
                    if (cache.get(id)?.value === value) cache.delete(id);
                });
            }
        }

        const values = unique.map(id => cache.get(id)!.value);
        while (cache.size > MAX_ENTRIES) cache.delete(cache.keys().next().value!);
        const result: Record<number, T> = {};
        const settled = await Promise.allSettled(values);
        const failure = settled.find(entry => entry.status === "rejected");
        if (failure && settled.every(entry => entry.status === "rejected")) throw failure.reason;
        settled.forEach((entry, index) => {
            if (entry.status === "fulfilled" && entry.value !== undefined) result[unique[index]] = entry.value;
        });
        return result;
    };
}
