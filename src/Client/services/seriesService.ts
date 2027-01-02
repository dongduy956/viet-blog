import type {
    CreateSeriesRequest,
    ListSeriesResponse,
    SeriesProfileMessage,
    UpdateSeriesRequest,
} from "@/libs/api";
import { privateApi, usePrivateApi, usePublicApi } from "@/libs/api";
import type { SWRConfiguration } from "swr";
import useSWRMutation from "swr/mutation";

export const SERIES_PATH = "/api/posts/series";

function listKey(before?: string, after?: string, limit: number = 20) {
    const params = new URLSearchParams();
    if (before) params.set("before", before);
    if (after) params.set("after", after);
    params.set("limit", String(limit));
    return SERIES_PATH + "?" + params.toString();
}

export function usePublicSeriesBySlug(slug: string) {
    return usePublicApi<{ series: SeriesProfileMessage }>(`${SERIES_PATH}/slug/${encodeURIComponent(slug)}`);
}

export function useSeries(
    before?: string,
    after?: string,
    limit?: number,
    swrConfig?: SWRConfiguration<ListSeriesResponse>,
) {
    const key =
        before || after || limit != null
            ? listKey(before, after, limit)
            : SERIES_PATH + "?limit=20";
    return usePrivateApi<ListSeriesResponse>(key, swrConfig);
}

export function useCreateSeries() {
    return useSWRMutation<
        SeriesProfileMessage,
        Error,
        string,
        CreateSeriesRequest
    >(SERIES_PATH, async (url, { arg }) => {
        const res = await privateApi.post<SeriesProfileMessage>(
            url,
            arg as unknown as Record<string, unknown>,
        );
        return res.data;
    });
}

export function useUpdateSeries() {
    return useSWRMutation<
        SeriesProfileMessage,
        Error,
        string,
        UpdateSeriesRequest
    >(SERIES_PATH, async (url, { arg }) => {
        const { id, ...body } = arg;
        const res = await privateApi.put<SeriesProfileMessage>(
            url + "/" + id,
            body,
        );
        return res.data;
    });
}

export function useDeleteSeries() {
    return useSWRMutation<{ success: boolean }, Error, string, number>(
        SERIES_PATH,
        async (_url, { arg: id }) => {
            const res = await privateApi.delete<{ success: boolean }>(
                SERIES_PATH + "/" + id,
            );
            return res.data;
        },
    );
}

export function useDeleteManySeries() {
    return useSWRMutation<{ deletedCount: number }, Error, string, number[]>(
        SERIES_PATH,
        async (url, { arg: ids }) => {
            const response = await privateApi.deleteWithBody<{ deletedCount: number }>(
                url + "/batch", { ids },
            );
            return response.data;
        },
    );
}
