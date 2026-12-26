# elkjs

The `dydo map` viewer, built from `viewer/package.json` with the versions pinned in
`viewer/pnpm-lock.yaml`, bundles [elkjs](https://github.com/kieler/elkjs) 0.12.0 into the browser code it
serves. The build minifies elkjs's interface, `elk-api.js`, and keeps its copyright headers at the top of the
script. It serves `elk-worker.min.js` byte for byte as elkjs publishes it.

Copyright (c) 2017, 2021 Kiel University and others.

elkjs is made available under the terms of the Eclipse Public License 2.0, or GPL-3.0-or-later as a
Secondary License (SPDX: EPL-2.0 OR GPL-3.0-or-later). dydo distributes it under the
[Eclipse Public License 2.0](epl-2.0.md). Its source code is available from
https://github.com/kieler/elkjs, tag 0.12.0, and from https://www.npmjs.com/package/elkjs.

## Inside elk-worker.min.js

The worker is Java compiled to JavaScript by GWT, and carries no notices of its own. elkjs 0.12.0's
`build.gradle` names the parts below; the holders and years are those of the headers in their sources.

| Part | Copyright | Licence | Source code |
|---|---|---|---|
| Eclipse Layout Kernel 0.12.0 | 2008-2026 Kiel University and others; 2016-2020 TypeFox GmbH and others; 2016 Christoph Daniel Schulze and others; 2020-2022 sdo and others | [EPL-2.0](epl-2.0.md) OR GPL-3.0-or-later | https://github.com/eclipse-elk/elk, tag v0.12.0 |
| Eclipse Modeling Framework, GWT port 2.12.4 (`com.genmymodel.emf.gwt`, `emf-common` and `emf-ecore`) | 2002-2012 IBM Corporation and others; 2002-2014 IBM Corporation, itemis AG, CEA, and others; 2002-2011 Ed Merks and others; 2009-2010 Kenn Hussey and others; 2008-2010 Zeligsoft Inc. and others; 2009 TIBCO Software Inc. and others | EPL-1.0, https://www.eclipse.org/legal/epl-v10.html | the `-sources.jar` files under https://repo1.maven.org/maven2/com/genmymodel/emf/gwt/ |
| Xerces regular expressions, in EMF | 1999-2004 The Apache Software Foundation | the Apache Software License 1.1, below | with EMF |
| Xtext `org.eclipse.xtext.xbase.lib` 2.36.0 | 2010-2023 itemis AG and others; 2017 Universite de Technologie de Belfort-Montbeliard and others; 2024 Lorenzo Bettini and others | [EPL-2.0](epl-2.0.md) | https://github.com/eclipse-xtext/xtext, tag v2.36.0 |
| Guava 31.1 | 2006-2021 The Guava Authors | [Apache License 2.0](apache-2.0.md) | https://github.com/google/guava, tag v31.1 |
| GWT 2.11.0, with its version of the Java library | 2006-2021 Google Inc.; 2009-2017 The Guava Authors; parts licensed to the Apache Software Foundation, some by way of the Android Open Source Project | [Apache License 2.0](apache-2.0.md) | https://github.com/gwtproject/gwt, tag 2.11.0 |

This product includes software developed by the Apache Software Foundation (http://www.apache.org/).

```text
The Apache Software License, Version 1.1


Copyright (c) 1999-2004 The Apache Software Foundation.  All rights
reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions
are met:

1. Redistributions of source code must retain the above copyright
   notice, this list of conditions and the following disclaimer.

2. Redistributions in binary form must reproduce the above copyright
   notice, this list of conditions and the following disclaimer in
   the documentation and/or other materials provided with the
   distribution.

3. The end-user documentation included with the redistribution,
   if any, must include the following acknowledgment:
      "This product includes software developed by the
       Apache Software Foundation (http://www.apache.org/)."
   Alternately, this acknowledgment may appear in the software itself,
   if and wherever such third-party acknowledgments normally appear.

4. The names "Xerces" and "Apache Software Foundation" must
   not be used to endorse or promote products derived from this
   software without prior written permission. For written
   permission, please contact apache@apache.org.

5. Products derived from this software may not be called "Apache",
   nor may "Apache" appear in their name, without prior written
   permission of the Apache Software Foundation.

THIS SOFTWARE IS PROVIDED ``AS IS'' AND ANY EXPRESSED OR IMPLIED
WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES
OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED.  IN NO EVENT SHALL THE APACHE SOFTWARE FOUNDATION OR
ITS CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT
LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF
USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND
ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT
OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF
SUCH DAMAGE.
====================================================================

This software consists of voluntary contributions made by many
individuals on behalf of the Apache Software Foundation and was
originally based on software copyright (c) 1999-2003, International
Business Machines, Inc., http://www.apache.org.  For more
information on the Apache Software Foundation, please see
<http://www.apache.org/>.
```
