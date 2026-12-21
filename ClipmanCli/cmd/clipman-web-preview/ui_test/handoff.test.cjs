const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const context = { URLSearchParams };
vm.runInNewContext(
  fs.readFileSync(path.join(__dirname, '../ui/handoff.js'), 'utf8'),
  context
);

const handoff = context.ClipmanHandoff;

test('handoff is enabled only by the private fragment flag', () => {
  assert.equal(handoff.parse(''), false);
  assert.equal(handoff.parse('#handoff=0'), false);
  assert.equal(handoff.parse('?handoff=return'), false);
  assert.equal(handoff.parse('#handoff=return'), true);
  assert.equal(handoff.parse('#other=value&handoff=return'), true);
});

test('copy labels and return instructions stay cross-platform', () => {
  assert.equal(handoff.copyLabel('Copy', false), 'Copy');
  assert.equal(handoff.copyLabel('Copy', true), 'Copy and return');
  assert.equal(handoff.copyLabel('Copy formatted', true), 'Copy formatted and return');
  assert.equal(handoff.returnInstruction(false, 4), '');
  assert.equal(
    handoff.returnInstruction(true, 4),
    'Returning to the previous application.'
  );
  assert.equal(
    handoff.returnInstruction(true, 1),
    'Copied. Return to the previous application and paste.'
  );
});
