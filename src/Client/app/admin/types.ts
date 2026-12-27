export interface LoginFormValues {
    username: string;
    password?: string;
    code?: string;
    remember: boolean;
}

export interface RegisterFormValues {
    email: string;
    username: string;
    displayName: string;
    password: string;
    confirmPassword: string;
    avatar?: File;
}
