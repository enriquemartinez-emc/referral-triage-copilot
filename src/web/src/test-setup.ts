import '@testing-library/jest-dom/vitest';

// jsdom has no scrollIntoView. Newer browsers return a promise from it, so an effect must not return its result.
Element.prototype.scrollIntoView = () => Promise.resolve() as unknown as void;
