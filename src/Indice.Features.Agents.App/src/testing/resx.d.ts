// The karma builder inlines .resx files as text (see the `loader` option of the test target in angular.json).
declare module '*.resx' {
  const content: string;
  export default content;
}
