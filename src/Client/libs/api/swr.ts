import useSWR, { SWRConfiguration, SWRResponse } from "swr";
import type {
    SWRMutationConfiguration,
    SWRMutationResponse,
} from "swr/mutation";
import useSWRMutation from "swr/mutation";
import { privateApi, publicApi } from "./base";
import { ApiResponse, HttpMethod, MutationOptions } from "./types";

const publicFetcher = async <T>(url: string): Promise<T> => {
    const res: ApiResponse<T> = await publicApi.get<T>(url);
    return res.data;
};

const privateFetcher = async <T>(url: string): Promise<T> => {
    const res: ApiResponse<T> = await privateApi.get<T>(url);
    return res.data;
};

export const usePublicApi = <T = unknown>(
    path: string | null | undefined | false,
    swrConfig?: SWRConfiguration<T, Error>,
): SWRResponse<T, Error> => {
    return useSWR<T, Error>(path, publicFetcher<T>, {
        revalidateOnFocus: false,
        errorRetryCount: 2,
        ...swrConfig,
    });
};

export const usePrivateApi = <T = unknown>(
    path: string | null | undefined | false,
    swrConfig?: SWRConfiguration<T, Error>,
): SWRResponse<T, Error> => {
    return useSWR<T, Error>(path, privateFetcher<T>, {
        revalidateOnFocus: false,
        errorRetryCount: 1,
        ...swrConfig,
    });
};

const mutationFetcher = <T>(
    api: typeof publicApi | typeof privateApi,
    method: HttpMethod,
) => {
    return async (url: string, { arg }: { arg: unknown }): Promise<T> => {
        let res: ApiResponse<T>;

        switch (method) {
            case "POST":
                res = await api.post<T>(
                    url,
                    arg as Record<string, unknown> | undefined,
                );
                break;
            case "PUT":
                res = await api.put<T>(
                    url,
                    arg as Record<string, unknown> | undefined,
                );
                break;
            case "PATCH":
                res = await api.patch<T>(
                    url,
                    arg as Record<string, unknown> | undefined,
                );
                break;
            case "DELETE":
                res = await api.delete<T>(url, {
                    params: arg as Record<
                        string,
                        string | number | boolean | undefined | null
                    >,
                });
                break;
        }

        return res.data;
    };
};

export const useApiMutation = <T = unknown>(
    path: string,
    method: HttpMethod = "POST",
    options?: SWRMutationConfiguration<T, Error, string, unknown> &
        MutationOptions,
): SWRMutationResponse<T, Error, string, unknown> => {
    const { auth = true, requestOptions, ...swrOptions } = options ?? {};
    const api = auth ? privateApi : publicApi;
    const key = requestOptions?.params
        ? `${path}?${new URLSearchParams(requestOptions.params as Record<string, string>).toString()}`
        : path;

    return useSWRMutation<T, Error, string, unknown>(
        key,
        mutationFetcher<T>(api, method),
        swrOptions,
    );
};

export const usePublicMutation = <T = unknown>(
    path: string,
    method: HttpMethod = "POST",
    options?: SWRMutationConfiguration<T, Error, string, unknown> &
        MutationOptions,
): SWRMutationResponse<T, Error, string, unknown> => {
    return useApiMutation<T>(path, method, { ...options, auth: false });
};

export const usePrivateMutation = <T = unknown>(
    path: string,
    method: HttpMethod = "POST",
    options?: SWRMutationConfiguration<T, Error, string, unknown> &
        MutationOptions,
): SWRMutationResponse<T, Error, string, unknown> => {
    return useApiMutation<T>(path, method, { ...options, auth: true });
};

