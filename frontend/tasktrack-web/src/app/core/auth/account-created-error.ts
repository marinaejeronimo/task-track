/** The account was created, but the login right after it failed for the given cause. */
export class AccountCreatedError extends Error {
  constructor(override readonly cause: unknown) {
    super('The account was created, but the login failed.');
  }
}
