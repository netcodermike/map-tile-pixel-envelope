'use strict';
const {test} = require('node:test');
const assert = require('node:assert/strict');
const {mkdtempSync,writeFileSync,rmSync} = require('node:fs');
const {tmpdir} = require('node:os');
const {join} = require('node:path');
const {execFileSync} = require('node:child_process');
const lesson = require('./model.js');
const initial = lesson.fields.map(f=>f[1]);
const edge = [1, 0, 180, "256"];

function compare(actual, expected) {
  if (typeof expected === 'number') {
    assert.ok(Number.isFinite(actual) && Math.abs(expected-actual) <= 1e-6*Math.max(1,Math.abs(expected)),
      'Expected '+expected+' but got '+actual);
  } else if (expected && typeof expected==='object') {
    if (Array.isArray(expected)) assert.equal(actual.length,expected.length);
    for (const [key,value] of Object.entries(expected)) compare(actual[key],value);
  } else assert.equal(actual,expected);
}

test('interactive example and edge case',()=>{
  const out=lesson.run(...edge);
  assert.deepEqual(out.check.locations[0].tile,[0,1]);
  const sample=lesson.run(...initial);
  assert.notEqual(sample.art,out.art);
  assert.equal(sample.cards.length,3);
  assert.ok(sample.table.length>1);
});

test('exported scenarios agree with the original program',()=>{
  const folder=mkdtempSync(join(tmpdir(),'atlas-test-'));
  try {
    const file=join(folder,'input.json');
    const [exe,...args]=["dotnet", "bin/Debug/net8.0/App.dll"];
    const flags=[];
    for (const params of [initial,edge,[initial[0]+(lesson.fields[0][4]??1),...initial.slice(1)]]) {
      const out=lesson.run(...params);
      assert.doesNotMatch(out.art,/NaN|Infinity|undefined|<script/i);
      const saved=typeof out.input==='string'?out.input:JSON.stringify(out.input);
      for (const prefix of ['','\uFEFF']) {
        writeFileSync(file,prefix+saved);
        const response=execFileSync(exe,[...args,file,...flags],{cwd:__dirname,encoding:'utf8',timeout:20000});
        const actual=JSON.parse(response);
        compare(actual,out.check);
      }
    }
  } finally {
    rmSync(folder,{recursive:true,force:true});
  }
});

test('lower and upper control settings produce a readable diagram',()=>{
  for (const [i,[,value,min,max]] of lesson.fields.entries()) {
    if (min === undefined) {
      const args=initial.slice();
      args[i]='<invalid>';
      assert.throws(()=>lesson.run(...args));
      continue;
    }
    for (const v of (Array.isArray(min)?min:[min,max])) {
      const args=initial.slice();
      args[i]=v;
      const result=lesson.run(...args);
      assert.doesNotMatch(result.art,/NaN|Infinity|undefined|<script/i);
      assert.ok(result.table.length>=1);
    }
  }
});
