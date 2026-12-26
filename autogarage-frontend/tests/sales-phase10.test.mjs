import {test} from 'node:test'
import assert from 'node:assert/strict'
import {quote,exact,payment} from '../src/features/sales/billing.js'
const p={productId:'A',productCode:'P-1',barcodes:['000123'],availableStock:20,qty:'2',sellingPrice:10,vatApplicable:true}
test('Exact barcode preserves zeros and rejects ambiguous results',()=>{
 assert.equal(exact({items:[p],totalCount:1},'000123'),p)
 assert.throws(()=>exact({items:[p],totalCount:1},'123'))
 assert.throws(()=>exact({items:[p,p],totalCount:2},'000123'))
 assert.throws(()=>exact({items:[p],totalCount:2},'P-1'))
})
test('OMR allocation and VAT after discount, with labour',()=>{
 const b=quote([p],'2','1',5)
 assert.equal(b.total,19.9);assert.equal(b.vat,0.9)
 assert.deepEqual(b.items,[{productId:'A',quantity:2}])
})
test('Taxable and exempt products share discount',()=>{
 const b=quote([p,{...p,productId:'B',vatApplicable:false}],'4','0',5)
 assert.deepEqual(b.rows,[18.9,18]);assert.equal(b.total,36.9)
})
test('Half baisa rounds up',()=>assert.equal(quote([{...p,qty:1,sellingPrice:.01}],0,0,5).total,.011))
test('Quantity and discount guards',()=>{
 for(const qty of ['0','-1','2.5','21'])assert.throws(()=>quote([{...p,qty}],0,0,5))
 assert.throws(()=>quote([p],'20.001',0,5))
})
test('Partial and full payments',()=>{
 assert.equal(payment('5',19.9),5);assert.equal(payment('14.900',14.9),14.9)
 for(const amount of ['0','0.0001','-5','14.901'])assert.throws(()=>payment(amount,14.9))
})
